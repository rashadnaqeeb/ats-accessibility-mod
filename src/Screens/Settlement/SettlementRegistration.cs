namespace ATSAccessibility.Screens.Settlement {
	/// <summary>The settlement map screen, its HUD stops and the settlement shortcuts.</summary>
	internal static class SettlementRegistration {
		public static void RegisterScreens() {
			Map.SettlementMap.RegisterScreens();
			var screen = new SettlementScreen();
			Map.SettlementMap.Screen = screen;
			ScreenManager.Register(screen);
		}
		public static void RegisterInput() {
			Map.SettlementMap.RegisterInput(); // first: it forgets the last load's map registrations
		}
		public static void RegisterSettings() {
			Map.SettlementMap.RegisterSettings();
		}
	}
}
