namespace ATSAccessibility.Screens.WorldMap {
	/// <summary>The world map screen with its hex cursor, its HUD stops and one-key tools, the
	/// embark view, and the world map's own popups.</summary>
	internal static class WorldMapRegistration {
		public static void RegisterScreens() {
			Map.HexMap.RegisterScreens();
			var screen = new WorldMapScreen();
			Map.HexMap.Screen = screen;
			ScreenManager.Register(screen);

			// The HUD's Tab stops, in order. Each declares the game's live HUD views afresh on every
			// render; "waiting" and "effects" are absent while they have nothing.
			var hud = Map.HexMap.Hud;
			hud.Add(WaitingStop.Key, 100, WaitingStop.Build);
			hud.Add(CycleStop.Key, 200, CycleStop.Build);
			hud.Add(EffectsStop.Key, 300, EffectsStop.Build);
			hud.Add(SealsStop.Key, 400, SealsStop.Build);
			hud.Add(CurrenciesStop.Key, 500, CurrenciesStop.Build);
			hud.Add(TutorialsStop.Key, 600, TutorialsStop.Build);
			hud.Add(WindowsStop.Key, 700, WindowsStop.Build);

			// Before the core's click on a hex (order 1000).
			Map.HexMap.AddActivator(900, IronmanEnding.Activate);

			ScreenManager.Register(new EmbarkingScreen());
			ScreenManager.Register(new CycleEndingScreen());
			ScreenManager.Register(new CycleEffectsPickScreen());
			ScreenManager.Register(new WorldEventScreen());
			ScreenManager.Register(new WorldEventRewardsScreen());
			ScreenManager.Register(new ModifierPickScreen());
			ScreenManager.Register(new SeasonalEffectsPickScreen());
			ScreenManager.Register(new WorldCycleEndScreen());
		}
		public static void RegisterInput() {
			Map.HexMap.RegisterInput(); // first: it forgets the last load's map registrations
			WorldMapKeys.RegisterInput();
		}
		public static void RegisterSettings() { }
	}
}
