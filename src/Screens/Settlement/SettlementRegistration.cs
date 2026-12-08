namespace ATSAccessibility.Screens.Settlement {
	/// <summary>The settlement map screen, its HUD stops and the settlement shortcuts.</summary>
	internal static class SettlementRegistration {
		public static void RegisterScreens() {
			Map.SettlementMap.RegisterScreens();
			var screen = new SettlementScreen();
			Map.SettlementMap.Screen = screen;
			ScreenManager.Register(screen);

			// The HUD's Tab stops, in order. Each declares the game's live HUD views afresh on every
			// render; "waiting" is absent while nothing waits.
			var hud = Map.SettlementMap.Hud;
			hud.Add(WaitingStop.Key, 100, WaitingStop.Build);
			hud.Add(BuildStop.Key, 200, BuildStop.Build);
			hud.Add(StatusStop.Key, 300, StatusStop.Build);
			hud.Add(SpeciesStop.Key, 400, SpeciesStop.Build);
			hud.Add(GoodsStop.Key, 500, GoodsStop.Build);
			hud.Add(WindowsStop.Key, 600, WindowsStop.Build);
		}
		public static void RegisterInput() {
			Map.SettlementMap.RegisterInput(); // first: it forgets the last load's map registrations
			QuickReadouts.RegisterInput();
			HudShortcuts.RegisterInput();
		}
		public static void RegisterSettings() {
			Map.MapSettings.Register();
		}
	}
}
