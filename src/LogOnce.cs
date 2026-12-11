using System;
using System.Collections.Generic;

namespace ATSAccessibility {
	/// <summary>
	/// The log for code that runs every frame or on every key. The same fault there would repeat
	/// sixty times a second, so each distinct line is written once per module load: an exception
	/// with its stack the first time, and nothing after. <see cref="Reset"/> starts afresh.
	/// </summary>
	public static class LogOnce {
		private static readonly HashSet<string> _seen = new HashSet<string>();
		private const int Max = 512; // a fault whose message varies cannot grow this forever

		/// <summary>An error line, the first time it is given.</summary>
		public static void Error(string message) {
			if (First(message)) Main.Log?.Error(message);
		}

		/// <summary>A contained exception, with its stack, the first time this fault is seen in
		/// this place. A fault is told apart by its type, message and throwing method.</summary>
		public static void Error(string what, Exception e) {
			if (First(what + "|" + UI.Graph.GraphErrors.Brief(e))) Main.Log?.Error(what + ": " + e);
		}

		/// <summary>A warning line, the first time it is given.</summary>
		public static void Warning(string message) {
			if (First(message)) Main.Log?.Warning(message);
		}

		private static bool First(string key) {
			lock (_seen) return _seen.Count < Max && _seen.Add(key);
		}

		/// <summary>Forget what was logged (module Dispose).</summary>
		public static void Reset() {
			lock (_seen) _seen.Clear();
		}
	}
}
