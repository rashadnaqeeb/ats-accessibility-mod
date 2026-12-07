namespace ATSAccessibility.Screens.BuildingsCivic {
	/// <summary>The hearth, glade events and ruins, the port, and the seal's popup.</summary>
	internal static class BuildingsCivicRegistration {
		public static void RegisterScreens() {
			HearthLayout.Register();
			RelicLayout.Register();
			PortLayout.Register();
			ScreenManager.Register(new SealScreen());
		}

		public static void RegisterInput() { }
		public static void RegisterSettings() { }
	}
}
