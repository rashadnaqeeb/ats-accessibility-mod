using System;

namespace ATSAccessibility.UI.Graph {
	/// <summary>
	/// The graph core's error channel. The core is BCL-only, so it cannot log: it reports a failure it
	/// contained (a throwing announcement part, a duplicate control id) here, and the host decides
	/// what to do with it. The navigator installs the hook and logs each distinct message once per
	/// screen. Null (tests, boot) drops reports.
	/// </summary>
	public static class GraphErrors {
		/// <summary>Receives each contained failure as one line. Must not throw; a throw is swallowed.</summary>
		public static Action<string> OnError;

		/// <summary>Pass a contained failure to <see cref="OnError"/>. Callers report the same message
		/// for the same fault, so the host can deduplicate by message.</summary>
		/// <summary>A failure with its exception. The same fault in the same place is passed on once:
		/// its full text, with the stack, is only written then, not every time it throws (a part that
		/// throws throws on every frame it is read).</summary>
		public static void Report(string what, Exception e) {
			if (OnError == null) return;
			string key = what + "|" + Brief(e);
			lock (_seen) {
				if (_seen.Count >= 256 || !_seen.Add(key)) return;
			}
			Report(what + ": " + e);
		}

		/// <summary>An exception told apart without formatting its stack: its type, message and
		/// the method that threw.</summary>
		public static string Brief(Exception e) {
			if (e == null) return "";
			string site = null;
			try { site = e.TargetSite?.Name; } catch { }
			return e.GetType().Name + ": " + e.Message + (site != null ? " in " + site : "");
		}

		private static readonly System.Collections.Generic.HashSet<string> _seen = new System.Collections.Generic.HashSet<string>();

		public static void Report(string message) {
			var hook = OnError;
			if (hook == null) return;
			try {
				hook(message);
			} catch {
				// The error channel must never become a new failure in the code that reported.
			}
		}
	}
}
