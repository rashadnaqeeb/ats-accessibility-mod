using System.Collections.Generic;

namespace ATSAccessibility.Input {
	/// <summary>
	/// Which actions cannot share a key, and who gives way when two of them do after the saved keys
	/// were loaded. No Unity and no game types, so the rules are unit tested.
	/// </summary>
	public static class KeyClashes {
		/// <summary>Whether two actions of these categories could both answer one key: they are of the
		/// same category, or one category is live whenever the other is.</summary>
		public static bool Clash(InputCategory a, InputCategory b) => a == b || Covers(a, b) || Covers(b, a);

		/// <summary>Whether the first category is live whenever the second is, whatever screen is up.</summary>
		public static bool Covers(InputCategory always, InputCategory other) {
			switch (always) {
				case InputCategory.Global: return true;
				case InputCategory.UI: return other == InputCategory.BuildingPanel;
				case InputCategory.SettlementAnywhere: return other != InputCategory.WorldMap && other != InputCategory.WorldMapAnywhere;
				case InputCategory.WorldMapAnywhere: return other == InputCategory.UI || other == InputCategory.WorldMap || other == InputCategory.Global;
				default: return false;
			}
		}

		/// <summary>One action's keys as they stand after loading.</summary>
		public sealed class ActionKeys {
			public string Action;
			public InputCategory Category;
			/// <summary>The player has changed the keys.</summary>
			public bool Changed;
			/// <summary>The action may not be left without a key.</summary>
			public bool Essential;
			/// <summary>The action's keys cannot change.</summary>
			public bool Fixed;
			public List<string> Chords = new List<string>();
		}

		/// <summary>A new version of the mod can bring a default key the player has long given to
		/// another action. The player's choice stands and the default gives way, unless that would
		/// leave an essential action with no key: then the player's action loses it, if it can.
		/// Answers who loses which key.</summary>
		public static List<(string action, string chord)> GiveWay(IReadOnlyList<ActionKeys> all) {
			var losses = new List<(string, string)>();
			foreach (var theirs in all) {
				if (theirs.Changed) continue;
				foreach (var mine in all) {
					if (!mine.Changed || !Clash(theirs.Category, mine.Category)) continue;
					foreach (string chord in theirs.Chords.ToArray()) {
						if (!mine.Chords.Contains(chord)) continue;
						var loser = CanLose(theirs) ? theirs : CanLose(mine) ? mine : null;
						if (loser == null) continue;
						loser.Chords.Remove(chord);
						losses.Add((loser.Action, chord));
					}
				}
			}
			return losses;
		}

		private static bool CanLose(ActionKeys keys) => !keys.Fixed && (!keys.Essential || keys.Chords.Count > 1);
	}
}
