#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using Mono.CSharp;

namespace ATSAccessibility.Dev {
	/// <summary>
	/// Wraps Mono.CSharp's REPL so the dev driver can POST C# and run it against the live game.
	/// State persists across calls (usings and variables from one eval are visible to the next)
	/// until the module reloads. Evaluated code sees only public members: the game assembly it
	/// compiles against is the real one, not the publicized copy. Use reflection, or a public
	/// helper in the module, to reach private state.
	///
	/// Four rules keep a session of many thousand evals healthy:
	///
	/// 1. The process's console is never touched. BepInEx patches <c>Console.SetOut</c>: a call
	///    does not replace the console writer, it only re-parents BepInEx's own writer. Saving
	///    <c>Console.Out</c>, redirecting and "restoring" it would make that writer its own
	///    parent, and the next console write anywhere in the process would never return. Output is
	///    captured through Mono.CSharp's own <c>InteractiveBase.Output</c> instead, which only
	///    the evaluator's <c>print</c> writes to. <c>Console.WriteLine</c> in evaluated code goes
	///    where the game's console output goes: BepInEx's log, readable with /log.
	///
	/// 2. Compiled code is reused. Mono.CSharp builds a new dynamic assembly for every compile,
	///    and this runtime can never unload one, so the same source polled a thousand times would
	///    leave a thousand assemblies behind. A compiled eval is cached by its source text and
	///    run again. The cache is dropped whenever a compile declares or redeclares a session
	///    variable, because code compiled earlier is bound to the variable's old slot.
	///
	/// 3. Evaluated code cannot hang the game for good. It runs on the main thread, so a loop that
	///    never ends freezes every frame. <see cref="Interrupt"/> aborts it from another thread.
	///
	/// 4. A failed compile leaves nothing broken behind. It stops halfway through building its
	///    class, and the dynamic assembly it started then holds an unfinished type, on which
	///    <c>Assembly.GetTypes</c> throws for good, or, once a failed attempt to finish it marked
	///    it done, lists as null. Anything that scans every loaded assembly's types trips over it:
	///    the game's Quantum Console does when the main menu loads, and the game reports a crash;
	///    the pathfinder does when a settlement loads, and the settlement never finishes loading.
	///    After each failed compile <see cref="MendAssemblies"/> finishes such a type or, failing
	///    that, drops it from its module.
	///
	/// Main thread only, except <see cref="Interrupt"/> and the counters.
	/// </summary>
	public sealed class CSharpEvaluator {
		private const int MaxCached = 512;

		private Evaluator _evaluator;
		private StringWriter _report; // compiler diagnostics land here

		private readonly Dictionary<string, CompiledMethod> _compiled = new Dictionary<string, CompiledMethod>();
		private readonly Dictionary<string, Func<bool>> _predicates = new Dictionary<string, Func<bool>>();

		// Mono.CSharp keeps the session's variables in a private dictionary and offers no public way
		// to learn that a compile declared one. Reflection into the compiler library (not the game)
		// is the only way to know when cached code went stale.
		private static readonly FieldInfo SessionFields =
			typeof(Evaluator).GetField("fields", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly FieldInfo ModuleTypes =
			typeof(System.Reflection.Emit.ModuleBuilder).GetField("types", BindingFlags.Instance | BindingFlags.NonPublic);
		private static readonly FieldInfo ModuleTypeCount =
			typeof(System.Reflection.Emit.ModuleBuilder).GetField("num_types", BindingFlags.Instance | BindingFlags.NonPublic);

		// Dynamic assemblies already found whole, or mended: each is looked at once.
		private readonly HashSet<Assembly> _sound = new HashSet<Assembly>();

		// What a compiled eval leaves in its result slot when it produced no value.
		private static readonly object NoValue = new object();

		private readonly object _abortLock = new object();
		private Thread _running;           // the thread inside evaluated code, else null
		private volatile bool _abortSent;
		private long _runningSinceTicks;   // Stopwatch timestamp, 0 when idle

		private long _compiles, _reuses, _aborts;

		/// <summary>Dynamic assemblies created by compiling since the game started. They are never
		/// unloaded, so this is the number to watch in a long session.</summary>
		public long Compiles => Interlocked.Read(ref _compiles);

		/// <summary>Evals and waits served from the cache, costing no new assembly.</summary>
		public long Reuses => Interlocked.Read(ref _reuses);

		public long Aborts => Interlocked.Read(ref _aborts);

		/// <summary>How long the current evaluated code has been running, in milliseconds. Zero
		/// when none is running. Safe from any thread.</summary>
		public long RunningMs {
			get {
				long since = Interlocked.Read(ref _runningSinceTicks);
				if (since == 0) return 0;
				return (System.Diagnostics.Stopwatch.GetTimestamp() - since) * 1000 / System.Diagnostics.Stopwatch.Frequency;
			}
		}

		/// <summary>Drop the session so the next eval builds a fresh one. Called after a module
		/// reload, so evaluated code binds against the new generation and only it.</summary>
		public void Reset() {
			_evaluator = null;
			_report = null;
			_compiled.Clear();
			_predicates.Clear();
		}

		/// <summary>Abort the evaluated code that is running now, from another thread. Returns false
		/// when none is running. The abort lands inside <see cref="Invoke"/>, which absorbs it; the
		/// game goes on, though whatever the code was changing may be half done.</summary>
		public bool Interrupt() {
			lock (_abortLock) {
				if (_running == null) return false;
				_abortSent = true;
				_running.Abort();
				return true;
			}
		}

		private void Initialize() {
			_report = new StringWriter();
			var ctx = new CompilerContext(new CompilerSettings(), new StreamReportPrinter(_report));
			_evaluator = new Evaluator(ctx);

			// Do not reference the core assemblies the evaluator already imports: adding them again
			// imports every type twice and makes even int and Select ambiguous. The seed set doubles
			// as the dedupe set.
			var referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
				"mscorlib", "System", "System.Core", "System.Xml", "System.Xml.Linq",
				"System.Configuration", "System.Data", "Mono.CSharp", "Mono.Security",
				"netstandard", "mcs",
			};
			foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies()) {
				if (asm.IsDynamic) continue; // earlier evals; thousands in a long session
				string name = asm.GetName().Name;
				if (string.IsNullOrEmpty(name) || !referenced.Add(name)) continue;
				// Old module generations stay in the AppDomain and carry the same types under other
				// assembly names. Referencing more than the current one makes every module type ambiguous.
				if (name.StartsWith("ATSAccessibility.Module", StringComparison.OrdinalIgnoreCase)
					&& !ReferenceEquals(asm, Modularity.ModuleLoader.CurrentAssembly)) continue;
				try { _evaluator.ReferenceAssembly(asm); } catch { /* not referenceable; ignore */ }
			}

			try {
				_evaluator.Run(
					"using System; using System.Linq; using System.Reflection; "
					+ "using System.Collections.Generic; using UnityEngine; using ATSAccessibility;");
			} catch { /* a missing default namespace should not sink the evaluator */ }
			_report.GetStringBuilder().Length = 0;
		}

		/// <summary>A fingerprint of the session's variables: it changes when a compile declares or
		/// redeclares one.</summary>
		private int SessionSignature() {
			var fields = SessionFields?.GetValue(_evaluator) as System.Collections.IDictionary;
			if (fields == null) return 0;
			int signature = fields.Count;
			foreach (System.Collections.DictionaryEntry entry in fields)
				signature = unchecked(signature * 31 + entry.Key.GetHashCode() * 17 + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(entry.Value));
			return signature;
		}

		/// <summary>Compile source into a runnable method, or fetch it from the cache. Null with
		/// <paramref name="error"/> set when it does not compile; null with no error when the source
		/// compiles to nothing runnable (a using directive).</summary>
		private CompiledMethod Compile(string source, bool cacheable, out string error) => Compile(source, cacheable, out error, out _);

		private CompiledMethod Compile(string source, bool cacheable, out string error, out string warnings) {
			error = null;
			warnings = null;
			if (cacheable && _compiled.TryGetValue(source, out var cached)) {
				Interlocked.Increment(ref _reuses);
				return cached;
			}

			_report.GetStringBuilder().Length = 0;
			int before = SessionFields != null ? SessionSignature() : 0;
			CompiledMethod method;
			string remainder;
			try {
				remainder = _evaluator.Compile(source, out method);
			} catch (Exception) {
				// A compile that throws rather than reporting errors: some failures (an anonymous
				// type in an internal compiler error) leave the session holding a type that can
				// no longer change, and every later compile throws. Start a fresh session (its
				// variables are lost) and try once more.
				MendAssemblies();
				Reset();
				Initialize();
				try {
					remainder = _evaluator.Compile(source, out method);
				} catch (Exception e) {
					error = "[compile] " + e.Message + " (in a fresh session)";
					MendAssemblies();
					return null;
				}
			}
			string diagnostics = _report.ToString().Trim();
			_report.GetStringBuilder().Length = 0;
			if (remainder != null) {
				error = "[compile] incomplete input (an unclosed bracket, brace or string?)";
				MendAssemblies();
				return null;
			}
			if (method == null) {
				// Errors, or nothing runnable (a using directive, which may still warn).
				if (diagnostics.Length > 0) error = "[compile] " + diagnostics;
				MendAssemblies();
				return null;
			}
			if (diagnostics.Length > 0) warnings = diagnostics; // it compiled: these are warnings
			Interlocked.Increment(ref _compiles);

			// A declaration moved a variable to a new slot: everything compiled before is bound to the old one.
			bool declared = SessionFields == null || SessionSignature() != before;
			if (declared) {
				_compiled.Clear();
				_predicates.Clear();
			} else if (cacheable) {
				if (_compiled.Count >= MaxCached) _compiled.Clear();
				_compiled[source] = method;
			}
			return method;
		}

		/// <summary>Make every dynamic assembly not yet looked at answer <c>GetTypes</c> again (rule 4).</summary>
		private void MendAssemblies() {
			try {
				foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies()) {
					if (!asm.IsDynamic || _sound.Contains(asm)) continue;
					if (Mend(asm)) _sound.Add(asm);
				}
			} catch (Exception e) {
				Main.Log?.Error("[eval] mending the evaluator's assemblies threw: " + e);
			}
		}

		// First finish each unfinished type (on this runtime even a failed CreateType marks it done
		// for GetTypes), then, if GetTypes still throws, drop the unfinished ones from the module.
		private static bool Mend(Assembly asm) {
			if (Whole(asm)) return true;
			if (ModuleTypes == null || ModuleTypeCount == null) return false;
			foreach (Module module in asm.GetModules()) {
				if (!(module is System.Reflection.Emit.ModuleBuilder builder)) continue;
				var types = ModuleTypes.GetValue(builder) as System.Reflection.Emit.TypeBuilder[];
				int count = (int)ModuleTypeCount.GetValue(builder);
				for (int i = 0; types != null && i < count; i++) {
					if (types[i] == null || types[i].IsCreated()) continue;
					try { types[i].CreateType(); } catch { /* a method with no body: dropped below if need be */ }
				}
			}
			if (Whole(asm)) return true;
			foreach (Module module in asm.GetModules()) {
				if (!(module is System.Reflection.Emit.ModuleBuilder builder)) continue;
				var types = ModuleTypes.GetValue(builder) as System.Reflection.Emit.TypeBuilder[];
				int count = (int)ModuleTypeCount.GetValue(builder);
				int kept = 0;
				for (int i = 0; types != null && i < count; i++)
					if (Finished(types[i])) types[kept++] = types[i];
				for (int i = kept; types != null && i < count; i++) types[i] = null;
				ModuleTypeCount.SetValue(builder, kept);
			}
			if (Whole(asm)) return true;
			Main.Log?.Error("[eval] " + asm.GetName().Name + " still has an unfinished type: anything that lists every loaded type may fail");
			return false;
		}

		// Every type listed, none of them null: a type whose finishing failed lists as null.
		private static bool Whole(Assembly asm) {
			try {
				foreach (var type in asm.GetTypes())
					if (type == null) return false;
				return true;
			} catch (ReflectionTypeLoadException) {
				return false;
			}
		}

		// Finished into a real type. CreateType on a finished one answers what it made, which is
		// null when making it failed.
		private static bool Finished(System.Reflection.Emit.TypeBuilder type) {
			if (type == null || !type.IsCreated()) return false;
			try {
				return type.CreateType() != null;
			} catch {
				return false;
			}
		}

		/// <summary>Run compiled code on this thread so that <see cref="Interrupt"/> can stop it.
		/// Returns false when it was aborted.</summary>
		private bool Invoke(Action run) {
			bool aborted = false;
			try {
				try {
					lock (_abortLock) { _running = Thread.CurrentThread; _abortSent = false; }
					Interlocked.Exchange(ref _runningSinceTicks, System.Diagnostics.Stopwatch.GetTimestamp());
					run();
				} finally {
					Interlocked.Exchange(ref _runningSinceTicks, 0);
					lock (_abortLock) { _running = null; }
				}
				// An abort sent a moment before the code finished may not have landed yet. Wait for it
				// here, inside the catch below, so it can never surface later in the game's own frame.
				if (_abortSent) Thread.Sleep(250);
			} catch (ThreadAbortException) {
				Thread.ResetAbort();
				aborted = true;
				Interlocked.Increment(ref _aborts);
			}
			return !aborted;
		}

		/// <summary>Turn a bool expression into a delegate, for /wait to run every frame. Null with
		/// <paramref name="error"/> set when it does not compile. The same expression is compiled
		/// once and reused.</summary>
		public Func<bool> CompilePredicate(string expression, out string error) {
			if (_evaluator == null) Initialize();
			error = null;
			string source = expression.Trim().TrimEnd(';');
			if (_predicates.TryGetValue(source, out var cached)) {
				Interlocked.Increment(ref _reuses);
				return cached;
			}
			// Evaluated as a lambda through the same path as /eval: the evaluator's separate
			// expression entry point fails on some game types.
			var method = Compile("new System.Func<bool>(() => (" + source + "));", cacheable: false, out error);
			if (method == null) {
				error = error ?? "not a bool expression";
				return null;
			}
			object result = NoValue;
			try { method(ref result); } catch (Exception e) { error = e.Message; return null; }
			var predicate = result as Func<bool>;
			if (predicate == null) { error = "not a bool expression"; return null; }
			if (_predicates.Count >= MaxCached) _predicates.Clear();
			_predicates[source] = predicate;
			return predicate;
		}

		/// <summary>Run a /wait predicate so that <see cref="Interrupt"/> can stop one that never
		/// returns. Throws what the predicate throws; an aborted predicate answers false and sets
		/// <paramref name="aborted"/>.</summary>
		public bool RunPredicate(Func<bool> predicate, out bool aborted) {
			bool value = false;
			aborted = !Invoke(() => value = predicate());
			return value;
		}

		/// <summary>Compile and run <paramref name="code"/>; return output and result or errors.</summary>
		public string Eval(string code) {
			if (_evaluator == null) Initialize();

			var method = Compile(code, cacheable: true, out string error, out string warnings);
			if (error != null) return error + "\n";
			if (method == null) return "(ok)\n";

			// print() in evaluated code writes here. These are Mono.CSharp's own fields, not the
			// process console, and they are put back exactly as found.
			var output = new StringWriter();
			TextWriter previousOutput = InteractiveBase.Output;
			TextWriter previousError = InteractiveBase.Error;
			InteractiveBase.Output = output;
			InteractiveBase.Error = output;

			object value = NoValue;
			Exception thrown = null;
			bool completed;
			try {
				completed = Invoke(() => {
					try { method(ref value); } catch (ThreadAbortException) { throw; } catch (Exception e) { thrown = e; }
				});
			} finally {
				InteractiveBase.Output = previousOutput;
				InteractiveBase.Error = previousError;
			}

			var sb = new StringBuilder();
			if (warnings != null) sb.Append("[compiler] ").Append(warnings).Append('\n');
			string captured = output.ToString();
			if (captured.Length > 0) {
				sb.Append(captured);
				if (!captured.EndsWith("\n")) sb.Append('\n');
			}
			if (!completed) sb.Append("[aborted] the code ran too long and was interrupted. Whatever it was changing may be half done.\n");
			if (thrown != null) sb.Append("[exception] ").Append(thrown).Append('\n');
			if (completed && thrown == null && !ReferenceEquals(value, NoValue)) sb.Append("=> ").Append(Format(value)).Append('\n');
			if (sb.Length == 0) sb.Append("(ok)\n");
			return sb.ToString();
		}

		private static string Format(object value) {
			if (value == null) return "null";
			if (value is string s) return s;
			if (value is System.Collections.IEnumerable items) {
				var sb = new StringBuilder();
				int n = 0;
				foreach (var item in items) {
					if (n++ > 0) sb.Append('\n');
					sb.Append(item == null ? "null" : item.ToString());
					if (n >= 500) { sb.Append("\n..."); break; }
				}
				return n == 0 ? "(empty)" : sb.ToString();
			}
			return value.ToString();
		}
	}
}
#endif
