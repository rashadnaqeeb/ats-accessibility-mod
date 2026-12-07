namespace ATSAccessibility.Screens.Common {
	/// <summary>Screens, input and settings shared across the game: popups, confirmations, the fallback popup screen.</summary>
	internal static class CommonRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new MainMenuScreen());
		}
		public static void RegisterInput() { }
		public static void RegisterSettings() { }
	}
}
