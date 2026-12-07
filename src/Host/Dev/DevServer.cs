#if DEBUG
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using ATSAccessibility.Modularity;
using BepInEx.Logging;

namespace ATSAccessibility.Dev {
	/// <summary>
	/// Dev-only driver inside the game: a loopback HTTP server, so a tester that can neither see
	/// the screen nor hear the speech can drive and observe the live mod. Debug builds only, and
	/// even then inert unless ATS_DEV=1 is set or the marker file <c>dev-server</c> sits in the
	/// plugin folder (the rig's deploy script writes it).
	///
	/// Host routes:
	///   GET  /health                 liveness and state, answered off the main thread.
	///   POST /eval?settle=MS&amp;timeout=MS  body = C#, run on the main thread. The reply ends with
	///                                the lines the code caused to be spoken. Code still running
	///                                after the timeout (default 20000) is interrupted.
	///   POST /wait?timeout=MS        body = C# bool expression, checked every frame until true.
	///   GET  /speech?since=N&amp;wait=MS lines spoken since cursor N; wait blocks for the next one.
	///   GET  /log?since=N&amp;grep=TEXT  BepInEx log lines (the mod's and Unity's).
	///   GET  /screenshot?path=P      write the frame to a PNG, reply with its path.
	///   POST /reload                 swap in the module build on disk.
	///   GET  /module                 the loaded module generation.
	///   POST /mute                   body = on | off | speech on|off | audio on|off.
	///   POST /quit                   close the game.
	/// The module adds its own routes on load (gui, input, type, loadsave, state).
	///
	/// Work that touches the game runs on the Unity main thread: the HTTP thread queues a job and
	/// blocks until <see cref="Pump"/> runs it.
	/// </summary>
	public sealed class DevServer {
		public static readonly DevServer Instance = new DevServer();

		public const string EnableEnv = "ATS_DEV";
		public const string PortEnv = "ATS_DEV_PORT";
		public const string EnableMarker = "dev-server";
		public const string MuteMarker = "dev-mute";
		public const string FpsMarker = "dev-fps";
		public const int DefaultPort = 8773;

		// handler(method, body, query). Runs on the HTTP thread; use OnMain to touch the game.
		private readonly Dictionary<string, Func<string, string, string, string>> _moduleRoutes
			= new Dictionary<string, Func<string, string, string, string>>(StringComparer.OrdinalIgnoreCase);
		private readonly object _routeLock = new object();

		private sealed class Job {
			public Func<string> Work;
			public string Result = "";
			public int State; // 0 pending, 1 running or done, 2 abandoned by a caller that timed out
			public readonly ManualResetEventSlim Done = new ManualResetEventSlim(false);
		}

		private sealed class WaitJob {
			public Func<bool> Predicate;
			public DateTime Deadline;
			public int Frames;
			public bool Satisfied;
			public string Error;
			public readonly System.Diagnostics.Stopwatch Timer = System.Diagnostics.Stopwatch.StartNew();
			public readonly ManualResetEventSlim Done = new ManualResetEventSlim(false);
		}

		private sealed class RingListener: ILogListener {
			private readonly LineRing _ring;
			public RingListener(LineRing ring) { _ring = ring; }
			public void LogEvent(object sender, LogEventArgs e) =>
				_ring.Add("[" + e.Level + ":" + e.Source.SourceName + "] " + e.Data);
			public void Dispose() { }
		}

		private readonly LineRing _speech = new LineRing(1000);
		private readonly LineRing _log = new LineRing(4000);
		private readonly CSharpEvaluator _evaluator = new CSharpEvaluator();
		private readonly ConcurrentQueue<Job> _jobs = new ConcurrentQueue<Job>();
		private readonly List<WaitJob> _waits = new List<WaitJob>();
		private DevHttpServer _http;
		private bool _enabled;
		private int _port;
		private long _frame;
		private long _lastPumpTicks;
		private bool _focused;
		private volatile bool _quit;

		public bool Enabled => _enabled;

		public void RegisterRoute(string route, Func<string, string, string, string> handler) { lock (_routeLock) _moduleRoutes[route] = handler; }

		public void UnregisterRoute(string route) { lock (_routeLock) _moduleRoutes.Remove(route); }

		public void ClearModuleRoutes() { lock (_routeLock) _moduleRoutes.Clear(); }

		/// <summary>Run work on the Unity main thread (next Pump) and block for its result.</summary>
		public string OnMain(Func<string> work, int timeoutSeconds = 30) {
			var job = new Job { Work = work };
			_jobs.Enqueue(job);
			if (!job.Done.Wait(TimeSpan.FromSeconds(timeoutSeconds))) {
				// Abandon it if it has not started: the caller will retry, and the work must not run twice.
				if (Interlocked.CompareExchange(ref job.State, 2, 0) == 0)
					return "[timeout] the main thread did not run the job within " + timeoutSeconds + "s (loading, or frozen?). It was cancelled; retry.\n";
				job.Done.Wait(); // it started just now: let it finish
			}
			job.Done.Dispose();
			return job.Result;
		}

		/// <summary>Record one spoken line. The module's speech layer calls this for every line,
		/// muted or not: the tester cannot hear, so this is how speech is observed.</summary>
		public void TapSpeech(string line) => _speech.Add(line);

		/// <summary>The cursor a later /speech?since= call would pass to see only newer lines.</summary>
		public long SpeechCursor => _speech.Next;

		/// <summary>Lines spoken since <paramref name="since"/>, as "index: text" lines.</summary>
		public string SpeechSince(long since) => _speech.Render(since, out _);

		private static bool DevEnabled(out string how) {
			how = null;
			if (Environment.GetEnvironmentVariable(EnableEnv) == "1") { how = "env"; return true; }
			try {
				if (File.Exists(Path.Combine(Main.ModDir, EnableMarker))) { how = "marker"; return true; }
			} catch { }
			return false;
		}

		public void Start() {
			if (!DevEnabled(out string how)) return;

			// Keep the player loop running while the window is not focused: the tester drives the
			// game from another process and the window never has focus.
			UnityEngine.Application.runInBackground = true;

			_port = DefaultPort;
			string p = Environment.GetEnvironmentVariable(PortEnv);
			if (!string.IsNullOrEmpty(p)) int.TryParse(p, out _port);

			Logger.Listeners.Add(new RingListener(_log));
			try {
				_http = new DevHttpServer(_port, HandleRequest);
				_http.Start();
				_enabled = true;
				Main.Log?.Log("Dev server on http://127.0.0.1:" + _port + " (gate: " + how + ")");
			} catch (Exception e) {
				Main.Log?.Error("Dev server failed to start: " + e);
			}
		}

		/// <summary>Run queued main-thread jobs and frame waits. Called once per frame.</summary>
		public void Pump() {
			if (!_enabled) return;
			UnityEngine.Application.runInBackground = true; // cheap insurance against a reset
			_frame++;
			_lastPumpTicks = DateTime.UtcNow.Ticks;
			_focused = UnityEngine.Application.isFocused;

			while (_jobs.TryDequeue(out Job job)) {
				if (Interlocked.CompareExchange(ref job.State, 1, 0) != 0) continue; // abandoned
				try { job.Result = job.Work() ?? ""; } catch (Exception e) { job.Result = "[host error] " + e + "\n"; }
				job.Done.Set();
			}

			for (int i = _waits.Count - 1; i >= 0; i--) {
				var w = _waits[i];
				w.Frames++;
				try {
					w.Satisfied = _evaluator.RunPredicate(w.Predicate, out bool aborted);
					if (aborted) w.Error = "the expression ran too long and was interrupted";
				} catch (Exception e) { w.Error = e.GetBaseException().Message; }
				if (w.Satisfied || w.Error != null || DateTime.UtcNow >= w.Deadline) {
					_waits.RemoveAt(i);
					w.Done.Set();
				}
			}

			if (_quit) UnityEngine.Application.Quit();
		}

		private static Dictionary<string, string> ParseQuery(string query) {
			var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			if (string.IsNullOrEmpty(query)) return map;
			foreach (string kv in query.Split('&')) {
				if (kv.Length == 0) continue;
				int eq = kv.IndexOf('=');
				string k = eq < 0 ? kv : kv.Substring(0, eq);
				string v = eq < 0 ? "" : kv.Substring(eq + 1);
				map[Uri.UnescapeDataString(k)] = Uri.UnescapeDataString(v.Replace('+', ' '));
			}
			return map;
		}

		private static long QueryLong(Dictionary<string, string> q, string name, long fallback) =>
			q.TryGetValue(name, out string v) && long.TryParse(v, out long n) ? n : fallback;

		// Runs on an HTTP thread.
		private string HandleRequest(string method, string path, string body) {
			string route = path;
			string query = "";
			int qi = path.IndexOf('?');
			if (qi >= 0) { route = path.Substring(0, qi); query = path.Substring(qi + 1); }
			var q = ParseQuery(query);

			if (route == "/health" || route == "/") return Health();

			if (route == "/eval" && method == "POST") {
				if (string.IsNullOrWhiteSpace(body)) return "[empty] POST C# source as the request body\n";
				long cursor = _speech.Next;
				string result = Eval(body, (int)QueryLong(q, "timeout", 20000));
				return result + SpokenSince(cursor, (int)QueryLong(q, "settle", 100));
			}

			if (route == "/wait" && method == "POST") return Wait(body, (int)QueryLong(q, "timeout", 10000));

			if (route == "/speech" && method == "GET") {
				long since = QueryLong(q, "since", 0);
				long wait = QueryLong(q, "wait", 0);
				if (wait > 0) _speech.WaitFor(since, (int)wait);
				string lines = _speech.Render(since, out long next);
				return "cursor: " + next + "\n" + lines;
			}

			if (route == "/log" && method == "GET") {
				q.TryGetValue("grep", out string grep);
				string lines = _log.Render(QueryLong(q, "since", 0), out long next, string.IsNullOrEmpty(grep) ? null : grep);
				return "cursor: " + next + "\n" + lines;
			}

			if (route == "/screenshot" && method == "GET") {
				q.TryGetValue("path", out string shotPath);
				return Screenshot(shotPath);
			}

			if (route == "/reload" && method == "POST")
				return OnMain(() => {
					string result = ModuleLoader.Reload();
					_evaluator.Reset(); // the next eval binds against the fresh generation
					return result;
				}, 60);

			if (route == "/module" && method == "GET") return ModuleLoader.Describe();

			if (route == "/mute" && method == "POST") return Mute(body);

			if (route == "/quit" && method == "POST") { _quit = true; return "quitting\n"; }

			Func<string, string, string, string> moduleHandler;
			lock (_routeLock) _moduleRoutes.TryGetValue(route, out moduleHandler);
			if (moduleHandler != null) return moduleHandler(method, body, query);

			var sb = new StringBuilder("[404] " + method + " " + route + "\nhost routes: /health /eval /wait /speech /log /screenshot /reload /module /mute /quit\nmodule routes:");
			lock (_routeLock) foreach (string r in _moduleRoutes.Keys) sb.Append(' ').Append(r);
			return sb.Append('\n').ToString();
		}

		/// <summary>Run an eval on the main thread with a watchdog: code that is still running after
		/// <paramref name="timeoutMs"/> is interrupted, so a loop that never ends cannot freeze the
		/// game for good.</summary>
		private string Eval(string body, int timeoutMs) {
			var job = new Job { Work = () => _evaluator.Eval(body) };
			_jobs.Enqueue(job);
			var waited = System.Diagnostics.Stopwatch.StartNew();
			bool interrupted = false;
			long interruptedAt = 0;
			while (!job.Done.Wait(100)) {
				if (Volatile.Read(ref job.State) == 0) {
					// Not started: the main thread is busy elsewhere (loading). Cancel after 30 seconds.
					if (waited.ElapsedMilliseconds > 30000 && Interlocked.CompareExchange(ref job.State, 2, 0) == 0)
						return "[timeout] the main thread did not run the eval within 30s (loading, or frozen?). It was cancelled; retry.\n";
					continue;
				}
				if (!interrupted && _evaluator.RunningMs > timeoutMs) {
					interrupted = _evaluator.Interrupt();
					interruptedAt = waited.ElapsedMilliseconds;
				} else if (interrupted && waited.ElapsedMilliseconds - interruptedAt > 10000) {
					// The abort did not land: the code is stuck somewhere it cannot be interrupted.
					return "[hung] the eval ran past " + timeoutMs + " ms and could not be interrupted. The game's main thread is stuck: stop and relaunch.\n";
				}
			}
			job.Done.Dispose();
			return job.Result;
		}

		private string Health() {
			long last = Interlocked.Read(ref _lastPumpTicks);
			double ago = last == 0 ? -1 : (DateTime.UtcNow.Ticks - last) / 10000.0;
			return "ok\n"
				+ "version: " + Main.Version + "\n"
				+ "plugin folder: " + Main.ModDir + "\n"
				+ "frame: " + _frame + "\n"
				+ "last frame ms ago: " + (ago < 0 ? "never" : ago.ToString("0")) + "\n"
				+ "window focused: " + (_focused ? "yes" : "no") + "\n"
				+ "module: " + (ModuleLoader.CurrentAssembly != null ? "gen " + ModuleLoader.Generation + " " + ModuleLoader.CurrentAssembly.GetName().Name : "none") + "\n"
				+ "speech muted: " + (Main.SpeechMuted ? "yes" : "no") + "\n"
				+ "audio muted: " + (Main.AudioMuted ? "yes" : "no") + "\n"
				+ "eval assemblies: " + _evaluator.Compiles + " (never unloaded; restart the game when this reaches tens of thousands)\n"
				+ "eval cache hits: " + _evaluator.Reuses + "\n"
				+ "evals interrupted: " + _evaluator.Aborts + "\n"
				+ "speech cursor: " + _speech.Next + "\n"
				+ "log cursor: " + _log.Next + "\n";
		}

		/// <summary>The lines spoken since <paramref name="cursor"/>, after waiting for speech to go
		/// quiet for <paramref name="settleMs"/>. Appended to replies, so one request both acts and listens.</summary>
		public string SpokenSince(long cursor, int settleMs) {
			if (settleMs > 0) {
				// Wait until no new line has arrived for settleMs, but never longer than 5 seconds.
				var total = System.Diagnostics.Stopwatch.StartNew();
				long seen = _speech.Next;
				while (total.ElapsedMilliseconds < 5000) {
					_speech.WaitFor(seen, settleMs);
					long now = _speech.Next;
					if (now == seen) break;
					seen = now;
				}
			}
			string lines = _speech.Render(cursor, out _);
			return lines.Length == 0 ? "spoken: nothing\n" : "spoken:\n" + lines;
		}

		private string Wait(string body, int timeoutMs) {
			if (string.IsNullOrWhiteSpace(body)) return "[empty] POST a C# bool expression as the request body\n";
			var job = new WaitJob { Deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs) };
			string compileError = OnMain(() => {
				job.Predicate = _evaluator.CompilePredicate(body, out string error);
				if (job.Predicate == null) return error ?? "did not compile";
				_waits.Add(job);
				return "";
			});
			if (compileError.Length > 0) return "[compile] " + compileError + "\n";
			if (!job.Done.Wait(timeoutMs + 5000)) {
				// Past its deadline and not released: either frames stopped, or the expression itself never returns.
				if (_evaluator.RunningMs > 5000) _evaluator.Interrupt();
				if (!job.Done.Wait(25000)) return "[timeout] the main thread stopped running frames\n";
			}
			job.Done.Dispose();
			if (job.Error != null) return "[exception] " + job.Error + "\n";
			return "satisfied: " + (job.Satisfied ? "yes" : "no") + "\nframes: " + job.Frames + "\nelapsed ms: " + job.Timer.ElapsedMilliseconds + "\n";
		}

		private string Mute(string body) {
			string b = (body ?? "").Trim().ToLowerInvariant();
			switch (b) {
				case "": break;
				case "on": Main.SpeechMuted = true; Main.AudioMuted = true; break;
				case "off": Main.SpeechMuted = false; Main.AudioMuted = false; break;
				case "speech on": Main.SpeechMuted = true; break;
				case "speech off": Main.SpeechMuted = false; break;
				case "audio on": Main.AudioMuted = true; break;
				case "audio off": Main.AudioMuted = false; break;
				default: return "[bad request] body: on | off | speech on | speech off | audio on | audio off (empty reports)\n";
			}
			return "speech muted: " + (Main.SpeechMuted ? "yes" : "no") + "\naudio muted: " + (Main.AudioMuted ? "yes" : "no") + "\n";
		}

		// ScreenCapture writes over the next frames: ask on the main thread, then wait here for
		// the file to appear and its size to settle.
		private string Screenshot(string path) {
			if (string.IsNullOrEmpty(path)) path = Path.Combine(Main.ModDir, "dev-shot.png");
			string asked = OnMain(() => {
				try { if (File.Exists(path)) File.Delete(path); } catch { }
				UnityEngine.ScreenCapture.CaptureScreenshot(path);
				return "requested";
			});
			if (asked != "requested") return asked;

			var timer = System.Diagnostics.Stopwatch.StartNew();
			while (timer.Elapsed.TotalSeconds < 8) {
				try {
					if (File.Exists(path)) {
						long size = new FileInfo(path).Length;
						if (size > 0) {
							Thread.Sleep(60);
							if (new FileInfo(path).Length == size) return path + "\n";
						}
					}
				} catch { }
				Thread.Sleep(50);
			}
			return "[timeout] screenshot not written within 8s\n";
		}
	}
}
#endif
