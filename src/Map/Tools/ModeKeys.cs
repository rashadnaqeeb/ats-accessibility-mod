using UnityEngine.InputSystem;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// The keys that exist only while a map mode is active. Modes share them, one per meaning: a
	/// mode that has no use for one lets it fall through to the map key on the same chord.
	/// </summary>
	internal static class ModeKeys {
		/// <summary>Space: put the building down, lay the road, select the tree.</summary>
		public const string Place = "settlement.mode.place";
		/// <summary>Enter: the same and leave the mode; in tree marking, apply the selection.</summary>
		public const string Finish = "settlement.mode.finish";
		/// <summary>Tab in tree marking: rectangle or single trees.</summary>
		public const string Toggle = "settlement.mode.toggle";
		/// <summary>C in tree marking: select every marked tree.</summary>
		public const string All = "settlement.mode.all";

		public static void RegisterInput() {
			var keys = SettlementMap.Keys;
			keys.RegisterModeKey(Place, "maptools.bind.mode.place").AddBinding(Key.Space);
			keys.RegisterModeKey(Finish, "maptools.bind.mode.finish").AddBinding(Key.Enter).AddBinding(Key.NumpadEnter);
			keys.RegisterModeKey(Toggle, "maptools.bind.mode.toggle").AddBinding(Key.Tab);
			keys.RegisterModeKey(All, "maptools.bind.mode.all").AddBinding(Key.C);
		}
	}
}
