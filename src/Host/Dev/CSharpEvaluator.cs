#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Mono.CSharp;

namespace ATSAccessibility.Dev {
	/// <summary>
	/// Wraps Mono.CSharp's REPL so the dev driver can POST C# and run it against the live game.
	/// State persists across calls (usings and variables from one eval are visible to the next)
	/// until the module reloads. Evaluated code sees only public members: the game assembly it
	/// compiles against is the real one, not the publicized copy. Use reflection, or a public
	/// helper in the module, to reach private state.
	///
	/// Main thread only: evaluated code touches Unity and game objects.
	/// </summary>
	public sealed class CSharpEvaluator {
		private Evaluator _evaluator;
		private StringWriter _report; // compiler diagnostics land here

		/// <summary>Drop the session so the next eval builds a fresh one. Called after a module
		/// reload, so evaluated code binds against the new generation and only it.</summary>
		public void Reset() => _evaluator = null;

		private void Initialize() {
			_report = new StringWriter();
			var ctx = new CompilerContext(new CompilerSettings(), new StreamReportPrinter(_report));
			_evaluator = new Evaluator(ctx);

			// Do not reference the core assemblies the evaluator already imports: adding them again
			// imports every type twice and makes even int and Select ambiguous. The seed set doubles
			// as the dedupe set.
			var referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
			{
				"mscorlib", "System", "System.Core", "System.Xml", "System.Xml.Linq",
				"System.Configuration", "System.Data", "Mono.CSharp", "Mono.Security",
				"netstandard", "mcs",
			};
			foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies()) {
				string name = asm.GetName().Name;
				if (string.IsNullOrEmpty(name) || asm.IsDynamic || !referenced.Add(name)) continue;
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
		}

		/// <summary>Turn a bool expression into a delegate, for /wait to run every frame. Null with
		/// <paramref name="error"/> set when it does not compile. The expression is evaluated as a
		/// lambda through the same path as /eval: the evaluator's separate Compile entry point fails
		/// on some game types.</summary>
		public Func<bool> CompilePredicate(string expression, out string error) {
			if (_evaluator == null) Initialize();
			error = null;
			int reportStart = _report.GetStringBuilder().Length;
			object result = null;
			bool set = false;
			try {
				_evaluator.Evaluate("new System.Func<bool>(() => (" + expression.Trim().TrimEnd(';') + "));", out result, out set);
			} catch (Exception e) {
				error = e.Message;
				return null;
			}
			string diagnostics = _report.ToString().Substring(reportStart).Trim();
			if (!set || !(result is Func<bool>) || diagnostics.Length > 0) {
				error = diagnostics.Length > 0 ? diagnostics : "not a bool expression";
				return null;
			}
			return (Func<bool>)result;
		}

		/// <summary>Compile and run <paramref name="code"/>; return output and result or errors.</summary>
		public string Eval(string code) {
			if (_evaluator == null) Initialize();

			var output = new StringWriter();
			TextWriter origOut = Console.Out;
			TextWriter origErr = Console.Error;
			int reportStart = _report.GetStringBuilder().Length;

			object value = null;
			bool hasValue = false;
			Exception thrown = null;

			Console.SetOut(output);
			Console.SetError(output);
			try {
				// Evaluate consumes one statement at a time and returns the rest; loop until done.
				string input = code;
				int guard = 0;
				while (!string.IsNullOrWhiteSpace(input) && guard++ < 10000) {
					string remainder;
					object res;
					bool resSet;
					try { remainder = _evaluator.Evaluate(input, out res, out resSet); } catch (Exception e) { thrown = e; break; }
					if (resSet) { value = res; hasValue = true; }
					if (_report.GetStringBuilder().Length > reportStart) break; // a compile diagnostic
					if (remainder == input) break; // no progress (incomplete input)
					input = remainder;
				}
			} finally {
				Console.SetOut(origOut);
				Console.SetError(origErr);
			}

			var sb = new StringBuilder();
			string captured = output.ToString();
			if (captured.Length > 0) {
				sb.Append(captured);
				if (!captured.EndsWith("\n")) sb.Append('\n');
			}
			string diagnostics = _report.ToString().Substring(reportStart).Trim();
			if (diagnostics.Length > 0) sb.Append("[compile] ").Append(diagnostics).Append('\n');
			if (thrown != null) sb.Append("[exception] ").Append(thrown).Append('\n');
			if (hasValue) sb.Append("=> ").Append(Format(value)).Append('\n');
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
