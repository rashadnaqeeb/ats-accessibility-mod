namespace ATSAccessibility.Screens.Guidance {
	/// <summary>Tutorials, help text and the encyclopedia.</summary>
	internal static class GuidanceRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new WikiScreen());
		}
		public static void RegisterInput() { }
		public static void RegisterSettings() { }
	}
}
