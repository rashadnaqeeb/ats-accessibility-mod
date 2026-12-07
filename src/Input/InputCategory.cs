namespace ATSAccessibility.Input {
	/// <summary>
	/// The input layer an action belongs to. Screens declare which categories they use
	/// (<see cref="ATSAccessibility.Screens.Screen.InputCategories"/>, in priority order); the live set
	/// is the union of every active screen's declaration, walked from the focused screen outward, plus
	/// <see cref="Global"/>. An identical chord bound in two live categories resolves to the
	/// higher-priority one (shadowing): the settlement screen can list [UI, Settlement] while the HUD
	/// is focused and [Settlement, UI] while the map has the keyboard, so the same arrows move through
	/// the HUD or move the map cursor. Conflict prevention therefore only applies within a category.
	/// </summary>
	public enum InputCategory {
		/// <summary>Always live, whatever screen is up and whether or not focus mode is on.</summary>
		Global,
		/// <summary>Menu navigation: arrows, Tab, Enter, Escape and the rest of the keys every menu
		/// shares. Dispatched into the navigator first.</summary>
		UI,
		/// <summary>The settlement map and its shortcuts: the tile cursor, speed, pause, the scanner,
		/// the quick readouts.</summary>
		Settlement,
		/// <summary>The world map's hex cursor and its shortcuts.</summary>
		WorldMap,
		/// <summary>Building placement mode: moving, rotating, placing and cancelling a building.</summary>
		Placement,
	}
}
