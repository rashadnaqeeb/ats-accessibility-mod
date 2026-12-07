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
