using System;
using System.Collections.Generic;
using System.Linq;

namespace ATSAccessibility.Looks {
	/// <summary>
	/// How one thing looks: a paragraph of sentences. Some are always said. Others belong to a state
	/// of the thing (its level, the storm, whether it works): such a slot holds one sentence for each
	/// condition, and says the one that holds now, or nothing.
	/// </summary>
	public sealed class LookText {
		/// <summary>The states this look knows, each with its values. The first is the value of a thing
		/// that is not standing anywhere, such as a building in the build menu.</summary>
		public readonly Dictionary<string, List<string>> States = new Dictionary<string, List<string>>();

		/// <summary>The slots: condition and sentence. A sentence that is always said has no condition.</summary>
		public readonly List<List<KeyValuePair<string, string>>> Slots = new List<List<KeyValuePair<string, string>>>();

		/// <summary>The paragraph. <paramref name="value"/> gives a state's value now, or null where
		/// the thing has none: then it is the state's first.</summary>
		public string Say(Func<string, string> value = null) {
			string Now(string state) => value?.Invoke(state) ?? (States.TryGetValue(state, out var values) ? values[0] : null);
			var said = new List<string>();
			foreach (var slot in Slots)
				foreach (var choice in slot) {
					if (!Holds(choice.Key, Now)) continue;
					said.Add(choice.Value);
					break;
				}
			return said.Count == 0 ? null : string.Join(" ", said);
		}

		// "storm=yes&level=1,2": every part must hold, and a part holds for any of its values.
		private static bool Holds(string condition, Func<string, string> now) {
			if (string.IsNullOrEmpty(condition)) return true;
			foreach (string part in condition.Split('&')) {
				int equals = part.IndexOf('=');
				string value = now(part.Substring(0, equals));
				if (value == null || !part.Substring(equals + 1).Split(',').Contains(value)) return false;
			}
			return true;
		}
	}
}
