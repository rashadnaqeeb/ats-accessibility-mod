using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using ATSAccessibility.Settings;
using Loadstar;
using Loadstar.Speech;

namespace ATSAccessibility.Speech {
	/// <summary>Which library speech goes through.</summary>
	public enum SpeechBackend {
		/// <summary>Nothing could be opened: lines are recorded and dropped.</summary>
		None,
		/// <summary>Loadstar (loadstar.dll), which reaches screen readers through Prism and has its own SAPI and clipboard voices.</summary>
		Loadstar,
		/// <summary>Plain Prism (prism.dll) through direct P/Invoke: the first fallback when Loadstar cannot load or speak.</summary>
		Prism,
		/// <summary>The system's SAPI 5 voice over COM, with no library of ours: the second fallback.</summary>
		Sapi,
		/// <summary>Lines are copied to the clipboard: the last fallback.</summary>
		Clipboard,
	}

	/// <summary>
	/// Owns the speech backend and the mod's queues. Normally that is a Loadstar speech context
	/// (<c>loadstar.dll</c> with <c>prism.dll</c> for the screen readers, both in the plugin folder)
	/// with two queues: the UI queue (0, sequential: announcements and menus) and the events queue
	/// (unlimited overlap). If Loadstar cannot load, cannot open, or has nothing better than the
	/// clipboard to speak through, the same API runs over a fallback instead: plain Prism, then SAPI,
	/// then the clipboard (<see cref="IFallbackBackend"/>), chosen automatically at
	/// <see cref="Initialize"/> with the reason logged. Under a fallback the voice pick still offers
	/// SAPI and the clipboard. The environment variable <c>ATS_SPEECH_BACKEND</c> (or a file
	/// <c>speech-backend.txt</c> in the plugin folder) set to <c>loadstar</c>, <c>prism</c>,
	/// <c>sapi</c> or <c>clipboard</c> forces one backend for testing.
	///
	/// The default config is the root Speech settings and drives all UI speech; the events system
	/// speaks specific things through additional <see cref="SpeechConfig"/>s. Every line reaches a
	/// backend through <see cref="Deliver"/>, the single chokepoint that strips rich text, records the
	/// line for the dev server and honours <see cref="Main.SpeechMuted"/>. <see cref="Tts"/> is the
	/// call-site facade. Nothing here needs a per-frame tick.
	/// </summary>
	public static class SpeechManager {
		/// <summary>The environment variable that forces a backend: <c>loadstar</c>, <c>prism</c>, <c>sapi</c> or <c>clipboard</c>.</summary>
		public const string BackendEnvVar = "ATS_SPEECH_BACKEND";

		/// <summary>A file in the plugin folder that forces a backend when the environment variable is
		/// unset; its first line is the backend's name. Easier to set than an environment
		/// variable for a game Steam launches inside CrossOver.</summary>
		public const string BackendMarkerFile = "speech-backend.txt";

		/// <summary>The sequential queue every announcement goes through (queue 0 always exists).</summary>
		public const uint UiQueue = 0;

		internal const int DefaultRate = 60;
		internal const int DefaultPitch = 50;
		internal const int DefaultVolume = 100;

		// How long Initialize waits for Loadstar's first probe of the voice tree.
		private const int ProbeWaitMs = 2000;

		private static bool _initialized;
		private static bool _opened;
		private static List<SpeechCategory> _tree;
		private static ulong _treeGeneration;
		// The fallback backends opened so far; null marks one that could not be opened.
		private static readonly Dictionary<SpeechBackend, IFallbackBackend> _fallbacks = new Dictionary<SpeechBackend, IFallbackBackend>();
		private static string _forced = "";
		private static string _forcedFrom;
		private static string _selection;
		private static string _failure;
		private static Status _lastLoadstarStatus = Status.Ok;
		private static string _lastFallbackError;

		/// <summary>The live Loadstar context; null when Loadstar is not the active backend.</summary>
		internal static SpeechContext Context { get; private set; }

		/// <summary>The unlimited-overlap queue the events system speaks through (Loadstar only;
		/// a fallback backend has one channel).</summary>
		public static uint EventQueue { get; private set; }

		/// <summary>The default speech config: the root Speech settings. Null until
		/// <see cref="RegisterSettings"/> runs; speech before then uses the default voice settings.</summary>
		public static SpeechConfig Default { get; private set; }

		/// <summary>The backend speech goes through right now.</summary>
		public static SpeechBackend Active { get; private set; }

		/// <summary>True once <see cref="Initialize"/> has run and a backend is open.</summary>
		public static bool Ready => _initialized && Active != SpeechBackend.None;

		/// <summary>The fallback backend that speaks for a voice pick; null while Loadstar is active or
		/// nothing is open. SAPI and the clipboard can be picked; any other pick means the fallback
		/// chosen at load.</summary>
		internal static IFallbackBackend FallbackFor(string voiceId) {
			if (Active == SpeechBackend.Loadstar || Active == SpeechBackend.None) return null;
			var picked = Active;
			if (voiceId == SpeechVoices.CategoryAuto(SpeechVoices.Sapi5Key)) picked = SpeechBackend.Sapi;
			else if (voiceId == SpeechVoices.CategoryAuto(SpeechVoices.ClipboardKey)) picked = SpeechBackend.Clipboard;
			return OpenFallback(picked, out _) ?? OpenFallback(Active, out _);
		}

		// ---- lifecycle ----

		/// <summary>Open the backend and arm speech. Call after settings load, so the saved voice
		/// pick applies from the first word. Reads <see cref="BackendEnvVar"/> once, when the backend
		/// opens. Safe to call again: the open backend is kept.</summary>
		public static void Initialize() {
			EnsureContext();
			_initialized = true;
			if (Context != null) {
				try {
					var st = Context.Resolve(DefaultProfile(), SpeechFeature.Speak, out var voice, out var fellBack, out _);
					Main.Log?.Log("[speech] default voice pick '" + (Default?.VoiceId ?? SpeechVoices.Auto) + "' resolves to "
						+ voice.ToString("x") + " (" + (Context.GetVoice(voice)?.Name ?? "?") + ")" + (fellBack ? " [fell back]" : "") + " " + st);
				} catch (Exception e) { Main.Log?.Warning("[speech] resolving the default voice failed: " + e.Message); }
			}
		}

		/// <summary>Open the backend if it is not open yet: Loadstar first, then the
		/// fallbacks, or the one <see cref="BackendEnvVar"/> forces. A failure is logged once and
		/// leaves speech recorded but silent; <see cref="ResetToPrism"/> tries again.</summary>
		public static void EnsureContext() {
			if (_opened) return;
			_opened = true;
			_selection = null;
			_failure = null;
			ReadForcedBackend();
			try {
				SelectBackend();
			} catch (Exception e) {
				_failure = "backend selection threw: " + e;
				CloseBackends();
			}
			if (Active == SpeechBackend.None)
				Main.Log?.Error("[speech] no speech backend: " + _failure);
			Main.Log?.Log("[speech] " + Describe().Replace("\n", "; "));
		}

		/// <summary>Release every native handle (module teardown before a hot reload). Safe after a
		/// partly failed <see cref="Initialize"/> and safe to call twice. The next generation, or a
		/// later <see cref="Initialize"/> in this one, opens the backend again.</summary>
		public static void Shutdown() {
			_initialized = false;
			CloseBackends();
			_opened = false;
		}

		// ---- settings ----

		/// <summary>A new Speech settings category with its localized label, for the settings root.</summary>
		public static CategorySetting NewCategory()
			=> new CategorySetting("speech", "speech.settings", localizationKey: "speech.settings");

		/// <summary>Build the default config into the Speech category (voice pick and voice settings)
		/// and adopt it as <see cref="Default"/>. Call before settings load.</summary>
		public static void RegisterSettings(CategorySetting speechCategory) {
			BuildConfigSchema(speechCategory);
			Default = new SpeechConfig(speechCategory);
		}

		/// <summary>One speech config's schema: the hidden voice pick, the button that opens the voice
		/// list, and the voice settings (rate, pitch, volume; each is shown only while the voice in use
		/// takes it). An additional config (<paramref name="inheritFrom"/> is the default's tree)
		/// inherits the default's values until overridden.</summary>
		public static void BuildConfigSchema(CategorySetting into, CategorySetting inheritFrom = null) {
			var config = new SpeechConfig(into, inheritFrom == null ? null : Default);
			into.Add(new StringSetting("voice", "speech.voice", "", "speech.voice") { Hidden = true });
			into.Add(new ActionSetting("voice_pick", "speech.voice", "speech.voice", () => Screens.Mod.VoiceListScreen.Open(config)) {
				Value = () => config.VoiceLabel,
			});
			var prm = new CategorySetting("params", "speech.params", localizationKey: "speech.params") { Inline = true };
			if (inheritFrom == null) BuildParams(prm);
			else BuildInheritParams(prm, inheritFrom.Get<CategorySetting>("params"));
			foreach (var child in prm.Children) {
				string key = child.Key;
				child.VisibleWhen = () => config.ParamApplies(key);
			}
			into.Add(prm);
		}

		// Loadstar's own scale: 0 to 100 maps to the library's 0 to 1, 50 is the voice's default rate or pitch.
		private static void BuildParams(CategorySetting into) {
			into.Add(new IntSetting("rate", "speech.params.rate", DefaultRate, 0, 100, 5, "speech.params.rate"));
			into.Add(new IntSetting("pitch", "speech.params.pitch", DefaultPitch, 0, 100, 5, "speech.params.pitch"));
			into.Add(new IntSetting("volume", "speech.params.volume", DefaultVolume, 0, 100, 5, "speech.params.volume"));
		}

		// Inherit-aware mirror of the voice settings: each int becomes a NullableIntSetting that
		// follows the default config's same int.
		private static void BuildInheritParams(CategorySetting into, CategorySetting defaultSub) {
			var scratch = new CategorySetting("params", "speech.params");
			BuildParams(scratch);
			foreach (var child in scratch.Children)
				if (child is IntSetting i)
					into.Add(new NullableIntSetting(i.Key, i.LocalizationKey, defaultSub?.Get<IntSetting>(i.Key), i.Min, i.Max, i.Step, i.LocalizationKey));
		}

		// ---- the voice tree ----

		/// <summary>The voice tree snapshot (categories in rank order with their voices), re-read when
		/// the library publishes a new generation. Empty under a fallback backend.</summary>
		public static IReadOnlyList<SpeechCategory> Tree() {
			if (Context == null) return Array.Empty<SpeechCategory>();
			try {
				ulong g = Context.Generation;
				if (_tree == null || g != _treeGeneration) {
					_tree = Context.GetTree();
					_treeGeneration = g;
				}
			} catch (Exception e) {
				Main.Log?.Warning("[speech] reading the voice tree failed: " + e.Message);
				if (_tree == null) _tree = new List<SpeechCategory>();
			}
			return _tree;
		}

		// ---- speaking ----

		/// <summary>Speak through the default config on the UI queue.</summary>
		public static void Speak(string text, bool interrupt = false) => Deliver(Default, UiQueue, text, interrupt, braille: false);

		/// <summary>Speak through the default config on the UI queue, with braille where the voice has it.</summary>
		public static void Output(string text, bool interrupt = false) => Deliver(Default, UiQueue, text, interrupt, braille: true);

		/// <summary>Cut the UI queue: what is speaking and what is pending.</summary>
		public static void Silence() => SilenceQueue(UiQueue);

		/// <summary>Speak an event line through <paramref name="config"/> on the events queue:
		/// synthesizer voices overlap, a screen reader queues as it always does.</summary>
		public static bool SpeakEvent(SpeechConfig config, string text)
			=> Deliver(config ?? Default, EventQueue, text, interrupt: false, braille: true);

		/// <summary>
		/// The single chokepoint between the mod and every backend. Strips rich text, records the
		/// line for the dev server exactly once, then hands it to the active backend unless
		/// <see cref="Main.SpeechMuted"/> is set, in which case no backend is called at all. True when
		/// the line was accepted or muted.
		/// </summary>
		internal static bool Deliver(SpeechConfig config, uint queue, string text, bool interrupt, bool braille) {
			if (string.IsNullOrEmpty(text)) return false;
			text = TextUtil.StripRichText(text);
			if (string.IsNullOrEmpty(text)) return false;
#if DEBUG
			Dev.DevServer.Instance.TapSpeech(text);
			LastRoute = DescribeRoute(config, interrupt);
#endif
			if (Muted) return true;
			if (!Ready) return false;
			try {
				switch (Active) {
					case SpeechBackend.Loadstar: {
						var flags = interrupt ? SpeakFlags.Interrupt : SpeakFlags.None;
						if (braille) flags |= SpeakFlags.BrailleToo;
						var profile = config != null ? config.Profile : DefaultProfile();
						var st = Context.Speak(queue, profile, text, flags, out _);
						if (st != _lastLoadstarStatus) {
							if (st != Status.Ok) Main.Log?.Warning("[speech] loadstar refused a line: " + st);
							_lastLoadstarStatus = st;
						}
						return st == Status.Ok;
					}
					default: {
						var backend = FallbackFor(config?.VoiceId);
						if (backend == null) return false;
						string error = backend.Output(text, interrupt, braille, config?.Rate ?? DefaultRate, config?.Volume ?? DefaultVolume);
						if (error != _lastFallbackError) {
							if (error != null) Main.Log?.Warning("[speech] " + backend.Name + " refused a line: " + error);
							_lastFallbackError = error;
						}
						return error == null;
					}
				}
			} catch (Exception e) {
				Main.Log?.Error("[speech] speaking failed: " + e.Message);
			}
			return false;
		}

		/// <summary>Cut one queue (the whole channel under a fallback). Does nothing while
		/// muted, so a muted test rig never stops the user's screen reader.</summary>
		internal static bool SilenceQueue(uint queue) {
			if (Muted || !Ready) return false;
			return StopBackend(queue);
		}

		/// <summary>The dev mute (<see cref="Main.SpeechMuted"/>). It exists only in debug builds: a
		/// release build can never be muted.</summary>
		private static bool Muted {
			get {
#if DEBUG
				return Main.SpeechMuted;
#else
				return false;
#endif
			}
		}

#if DEBUG
		/// <summary>Where the last line went, or would have gone with speech on: the backend, the voice
		/// and its settings, and whether it interrupted. Recorded while muted too, so a voice change can
		/// be tested without sound.</summary>
		public static string LastRoute { get; private set; }

		private static string DescribeRoute(SpeechConfig config, bool interrupt) {
			try {
				string settings = "rate " + (config?.Rate ?? DefaultRate) + ", volume " + (config?.Volume ?? DefaultVolume);
				string how = interrupt ? ", interrupting" : ", queued";
				if (!Ready) return "nowhere: no backend" + how;
				if (Active == SpeechBackend.Loadstar) return "loadstar: " + VoiceName(config) + ", " + settings + how;
				var backend = FallbackFor(config?.VoiceId);
				return backend?.GetType().Name + ": " + backend?.Name + (backend != null && backend.TakesVoiceSettings ? ", " + settings : "") + how;
			} catch (Exception e) {
				return "unknown: " + e.Message;
			}
		}

		private static bool _wasMuted;

		/// <summary>Called every frame in debug builds: the moment the dev mute goes on, cut whatever
		/// is already queued, so no line spoken just before the mute is still heard after it.</summary>
		internal static void MuteWatch() {
			bool muted = Main.SpeechMuted;
			if (muted && !_wasMuted && Ready) {
				StopBackend(UiQueue);
				if (EventQueue != 0) StopBackend(EventQueue);
			}
			_wasMuted = muted;
		}
#endif

		private static bool StopBackend(uint queue) {
			try {
				switch (Active) {
					case SpeechBackend.Loadstar:
						Context.Stop(queue);
						Context.Flush(queue);
						return true;
					default:
						foreach (var backend in _fallbacks.Values) backend?.Stop();
						return true;
				}
			} catch (Exception e) {
				Main.Log?.Error("[speech] silencing failed: " + e.Message);
			}
			return false;
		}

		/// <summary>The profile used when no config exists yet: the root auto voice at the default settings.</summary>
		private static Profile DefaultProfile() {
			if (Default != null) return Default.Profile;
			var p = Profile.Default;
			p.Rate = DefaultRate / 100f;
			p.Pitch = DefaultPitch / 100f;
			p.Volume = DefaultVolume / 100f;
			return p;
		}

		private static string VoiceName(SpeechConfig config) {
			if (config != null) return config.ResolvedVoiceName;
			if (Context != null) {
				Context.Resolve(DefaultProfile(), SpeechFeature.Speak, out var voice, out _, out _);
				return Context.GetVoice(voice)?.Name ?? "";
			}
			return FallbackFor(SpeechVoices.Auto)?.Name ?? "";
		}

		// ---- recovery ----

		/// <summary>Panic recovery, bound to a global key: force the default config back to Automatic
		/// (the screen reader, else the best voice) and re-probe, so a reader started after the game,
		/// or a stuck pick, cannot keep the mod silent. With no backend open it tries to open one
		/// again. Safe to call any time.</summary>
		public static void ResetToPrism() {
			if (!_initialized) return;
			Main.Log?.Log("[speech] reset to the automatic voice requested");
			try {
				switch (Active) {
					case SpeechBackend.None:
						CloseBackends();
						_opened = false;
						EnsureContext();
						break;
					case SpeechBackend.Loadstar:
						Context.Refresh();
						break;
					default:
						// Plain Prism may find a reader started since; a lower fallback may be able to
						// give way to a better backend by now.
						if (Active == SpeechBackend.Prism) {
							if (!OpenFallback(Active, out _).Reacquire(out var reason)) Main.Log?.Warning("[speech] " + reason);
						} else {
							CloseBackends();
							_opened = false;
							EnsureContext();
						}
						break;
				}
			} catch (Exception e) {
				Main.Log?.Error("[speech] reset failed: " + e.Message);
			}
			Default?.Tree?.Get<StringSetting>("voice")?.Set(SpeechVoices.Auto); // saved
			string name = "";
			try { name = VoiceName(Default); } catch (Exception e) { Main.Log?.Warning("[speech] naming the voice failed: " + e.Message); }
			if (string.IsNullOrEmpty(name)) name = Loc.T("speech.voice.none");
			Output(Loc.T("speech.reset", new { voice = name }), interrupt: true);
		}

		// ---- backend selection ----

		private static void ReadForcedBackend() {
			_forced = "";
			_forcedFrom = null;
			string value = null;
			try { value = Environment.GetEnvironmentVariable(BackendEnvVar); } catch (Exception) { }
			if (!string.IsNullOrWhiteSpace(value)) {
				_forcedFrom = "environment variable " + BackendEnvVar;
			} else {
				var marker = NativePath(BackendMarkerFile);
				if (marker != null) {
					try {
						using (var reader = new StreamReader(marker)) value = reader.ReadLine();
						_forcedFrom = BackendMarkerFile;
					} catch (Exception e) { Main.Log?.Warning("[speech] could not read " + marker + ": " + e.Message); }
				}
			}
			value = (value ?? "").Trim().ToLowerInvariant();
			if (value == "loadstar" || FallbackNamed(value) != SpeechBackend.None) {
				_forced = value;
			} else {
				if (value.Length > 0 && value != "auto")
					Main.Log?.Warning("[speech] " + _forcedFrom + " is '" + value + "'; expected loadstar, prism, sapi or clipboard. Choosing automatically.");
				_forcedFrom = null;
			}
		}

		private static void SelectBackend() {
			if (_forced == "loadstar") {
				if (OpenLoadstar(out var why)) Choose(SpeechBackend.Loadstar, "forced by " + _forcedFrom);
				else _failure = "loadstar (forced by " + _forcedFrom + "): " + why;
				return;
			}
			if (_forced.Length > 0) {
				var backend = FallbackNamed(_forced);
				if (OpenFallback(backend, out var why) != null) Choose(backend, "forced by " + _forcedFrom);
				else _failure = _forced + " (forced by " + _forcedFrom + "): " + why;
				return;
			}

			if (OpenLoadstar(out var loadstarWhy)) {
				var weak = LoadstarCannotSpeak();
				if (weak == null) { Choose(SpeechBackend.Loadstar, "automatic"); return; }
				// Loadstar opened but has nothing better than the clipboard. Plain Prism or SAPI may
				// still reach a voice, so try them; the clipboard is the last of them too. One Prism
				// context at a time: Loadstar holds its own, so close Loadstar first.
				Main.Log?.Warning("[speech] " + weak + "; trying the fallbacks");
				CloseBackends();
				loadstarWhy = weak;
			} else {
				Main.Log?.Warning("[speech] loadstar unavailable (" + loadstarWhy + "); trying the fallbacks");
			}
			string failures = "loadstar: " + loadstarWhy;
			foreach (var backend in new[] { SpeechBackend.Prism, SpeechBackend.Sapi, SpeechBackend.Clipboard }) {
				if (OpenFallback(backend, out var why) != null) { Choose(backend, "automatic fallback: " + failures); return; }
				failures += "; " + backend.ToString().ToLowerInvariant() + ": " + why;
			}
			_failure = failures; // not reached while the clipboard always opens
		}

		private static SpeechBackend FallbackNamed(string name) {
			switch (name) {
				case "prism": return SpeechBackend.Prism;
				case "sapi": return SpeechBackend.Sapi;
				case "clipboard": return SpeechBackend.Clipboard;
				default: return SpeechBackend.None;
			}
		}

		private static void Choose(SpeechBackend backend, string why) {
			Active = backend;
			_selection = why;
			_lastLoadstarStatus = Status.Ok;
			_lastFallbackError = null;
		}

		private static bool OpenLoadstar(out string reason) {
			reason = Preload("loadstar.dll");
			if (reason != null) return false;
			SpeechContext ctx = null;
			try {
				var t0 = DateTime.UtcNow;
				// Pass prism.dll's full path: Loadstar would also look beside itself, but naming it
				// leaves nothing to the loader's search order under Wine.
				ctx = SpeechContext.Open(NativePath("prism.dll"));
				while (ctx.Generation == 0 && (DateTime.UtcNow - t0).TotalMilliseconds < ProbeWaitMs)
					Thread.Sleep(2);
				var generation = ctx.Generation;
				EventQueue = ctx.CreateQueue(QueueOptions.Unlimited);
				Context = ctx;
				_tree = null;
				var prism = ctx.PrismVersion;
				Main.Log?.Log("[speech] loadstar open in " + (DateTime.UtcNow - t0).TotalMilliseconds.ToString("F0") + " ms"
					+ (generation == 0 ? " (first probe not published yet)" : "")
					+ "; prism: " + (string.IsNullOrEmpty(prism) ? "not loaded" : prism));
				return true;
			} catch (DllNotFoundException e) {
				reason = "loadstar.dll could not be loaded (a library it needs is missing?): " + e.Message;
			} catch (EntryPointNotFoundException e) {
				reason = "loadstar.dll is too old (missing lv_* exports): " + e.Message;
			} catch (Exception e) {
				reason = "loadstar failed to open: " + e.Message;
			}
			try { ctx?.Dispose(); } catch (Exception e) { Main.Log?.Warning("[speech] loadstar dispose after failure: " + e.Message); }
			Context = null;
			EventQueue = 0;
			return false;
		}

		// Null when Loadstar has a real voice to speak through; otherwise why not.
		private static string LoadstarCannotSpeak() {
			// The automatic voice, not the saved pick: a player who picked the clipboard meant it.
			var st = Context.Resolve(Profile.Default, SpeechFeature.Speak, out var voice, out _, out _);
			if (st != Status.Ok) return "loadstar has no voice that can speak (" + st + ")";
			if (Context.Generation == 0) return null; // not probed yet: trust it
			var leaf = Context.GetVoice(voice);
			if (leaf == null) return null;
			foreach (var cat in Tree())
				if (cat.Id == leaf.Category && cat.Key == SpeechVoices.ClipboardKey)
					return "loadstar's best voice is the clipboard";
			return null;
		}

		// The open backend of this kind, opening it on first use. Null when it cannot be opened; that
		// is remembered until the backends are closed (F9, a reload), not retried for every line.
		private static IFallbackBackend OpenFallback(SpeechBackend kind, out string reason) {
			reason = null;
			if (_fallbacks.TryGetValue(kind, out var open)) return open;
			IFallbackBackend backend;
			switch (kind) {
				case SpeechBackend.Prism:
					reason = Preload("prism.dll");
					backend = new PrismBackend();
					break;
				case SpeechBackend.Sapi: backend = new SapiBackend(); break;
				case SpeechBackend.Clipboard: backend = new ClipboardBackend(); break;
				default: return null;
			}
			if (reason == null && backend.Open(out reason)) {
				_fallbacks[kind] = backend;
				return backend;
			}
			_fallbacks[kind] = null;
			Main.Log?.Warning("[speech] " + kind + " could not be opened: " + reason);
			return null;
		}

		private static void CloseBackends() {
			var ctx = Context;
			Context = null;
			EventQueue = 0;
			_tree = null;
			_treeGeneration = 0;
			if (ctx != null) {
				try { ctx.Dispose(); } catch (Exception e) { Main.Log?.Error("[speech] loadstar dispose: " + e.Message); }
			}
			foreach (var backend in _fallbacks.Values) {
				try { backend?.Close(); } catch (Exception e) { Main.Log?.Error("[speech] closing " + backend.GetType().Name + ": " + e.Message); }
			}
			_fallbacks.Clear();
			Active = SpeechBackend.None;
		}

		// ---- natives ----

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern IntPtr LoadLibraryW(string path);

		private static string NativePath(string file) {
			if (string.IsNullOrEmpty(Main.ModDir)) return null;
			var path = Path.Combine(Main.ModDir, file);
			return File.Exists(path) ? path : null;
		}

		// Load a native library by full path before its by-name DllImport resolves, so a failure
		// reports the Win32 error (126: a dependency is missing; 193: wrong architecture) instead of
		// a bare DllNotFoundException. The host's SetDllDirectory would find it too. Null on success.
		private static string Preload(string file) {
			var path = NativePath(file);
			if (path == null) return file + " is not in " + (Main.ModDir ?? "the plugin folder");
			if (Environment.OSVersion.Platform != PlatformID.Win32NT) return null;
			try {
				if (LoadLibraryW(path) == IntPtr.Zero)
					return "LoadLibrary(" + path + ") failed with Win32 error " + Marshal.GetLastWin32Error();
			} catch (Exception e) {
				return "LoadLibrary(" + path + ") threw: " + e.Message;
			}
			return null;
		}

		// ---- diagnostics ----

		/// <summary>A short plain-text account of the speech layer for the dev tooling and the log:
		/// the active backend and why, the voice, and whether initialization succeeded. Not localized:
		/// it is diagnostic output, never spoken.</summary>
		public static string Describe() {
			var sb = new StringBuilder();
			sb.Append("backend: ").Append(Active.ToString().ToLowerInvariant());
			if (_selection != null) sb.Append(" (").Append(_selection).Append(')');
			sb.Append("\ninitialized: ").Append(_initialized ? "yes" : "no");
			sb.Append(", backend open: ").Append(Active != SpeechBackend.None ? "yes" : "no");
			try {
				if (Active == SpeechBackend.Loadstar && Context != null) {
					var prism = Context.PrismVersion;
					sb.Append("\nprism inside loadstar: ").Append(string.IsNullOrEmpty(prism) ? "not loaded" : prism);
					sb.Append("\nvoice tree generation ").Append(Context.Generation).Append(':');
					foreach (var cat in Tree()) {
						sb.Append(' ').Append(cat.Key).Append('[');
						for (int i = 0; i < cat.Voices.Count; i++) {
							if (i > 0) sb.Append(", ");
							sb.Append(cat.Voices[i].Name);
						}
						sb.Append(']');
					}
					var st = Context.Resolve(DefaultProfile(), SpeechFeature.Speak, out var voice, out var fellBack, out _);
					var leaf = Context.GetVoice(voice);
					sb.Append("\nvoice: pick ").Append(Default?.VoiceId ?? SpeechVoices.Auto).Append(" resolves to ")
						.Append(leaf?.Name ?? "nothing").Append(" (").Append(st);
					if (fellBack) sb.Append(", fell back");
					if (leaf != null && leaf.Has(SpeechFeature.ScreenReader)) sb.Append(", screen reader");
					sb.Append(')');
				} else {
					var backend = FallbackFor(Default?.VoiceId);
					if (backend != null) sb.Append("\nvoice: pick ").Append(Default?.VoiceId ?? SpeechVoices.Auto).Append(" speaks through ").Append(backend.Name);
				}
			} catch (Exception e) {
				sb.Append("\nstate read failed: ").Append(e.Message);
			}
			if (_failure != null) sb.Append("\nfailure: ").Append(_failure);
#if DEBUG
			sb.Append("\nlast line: ").Append(LastRoute ?? "none");
#endif
			sb.Append("\nmuted: ").Append(Muted ? "yes" : "no");
			return sb.ToString();
		}
	}
}
