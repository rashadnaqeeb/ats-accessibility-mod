namespace ATSAccessibility.Screens {
	/// <summary>
	/// The stack layers screens sit on (<see cref="Screen.Layer"/>): higher is on top, and the
	/// highest active screen has the keyboard. Use these names, with a small offset where two
	/// screens of one band can be up together.
	/// </summary>
	public static class Layers {
		/// <summary>The scene itself: main menu, settlement, world map.</summary>
		public const int Base = 0;

		/// <summary>A panel docked on the scene: a building panel, the embark view.</summary>
		public const int Panel = 10;

		/// <summary>The game's popups. <see cref="PopupScreen{T}"/> adds the popup's place in
		/// the game's own popup order, so the popup the game shows on top is the focused one.</summary>
		public const int Popup = 100;

		/// <summary>What the game shows over its popups: the key binding prompt, pick lists and
		/// amount pickers opened from a popup, the bug report form.</summary>
		public const int Overlay = 150;

		/// <summary>The mod's own menus. Never hidden by a game popup.</summary>
		public const int Mod = 200;
	}
}
