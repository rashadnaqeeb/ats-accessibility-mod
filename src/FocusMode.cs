namespace ATSAccessibility {
	/// <summary>
	/// While active, the mod owns the keyboard: the game's own key actions are held off (except the
	/// ones the focused screen allows through <see cref="Screens.Screen.AllowsGameAction"/>) and the
	/// mod's screen categories are live. While inactive only the Global category is live and the
	/// navigator stays silent.
	///
	/// STUB: this only records the flag. The real body (blocking the game's input actions) is written
	/// separately; this surface is what the rest of the mod uses.
	/// </summary>
	public static class FocusMode {
		private static bool _active;

		public static bool Active => _active;

		public static void Set(bool on) => _active = on;

		public static void Toggle() => Set(!Active);

		/// <summary>Per-frame upkeep, called before input is read.</summary>
		public static void Tick() { }
	}
}
