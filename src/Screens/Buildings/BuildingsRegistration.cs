namespace ATSAccessibility.Screens.Buildings {
	/// <summary>The building panel and the sections every building shares.</summary>
	internal static class BuildingsRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new BuildingScreen());
			CommonSections.Register();
			PanelLayouts.Register();
		}

		public static void RegisterInput() => BuildingScreen.RegisterKeys();
		public static void RegisterSettings() { }
	}
}
