namespace ATSAccessibility.Screens.WorldMap {
	/// <summary>The world map screen, its hex cursor, the field panel, embark, capital and upgrades.</summary>
	internal static class WorldMapRegistration {
		public static void RegisterScreens() {
			Map.HexMap.RegisterScreens();
			var screen = new WorldMapScreen();
			Map.HexMap.Screen = screen;
			ScreenManager.Register(screen);
		}
		public static void RegisterInput() {
			Map.HexMap.RegisterInput(); // first: it forgets the last load's map registrations
		}
		public static void RegisterSettings() { }
	}
}
