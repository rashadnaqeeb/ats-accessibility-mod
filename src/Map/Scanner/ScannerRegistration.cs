namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// The scanner's place in the module's load, called from <c>ModuleMain</c> after the map areas:
	/// keys, settings, and what must be undone before a reload.
	/// </summary>
	internal static class ScannerRegistration {
		public static void RegisterInput() {
			// The first of the scanner's registrations in a load: forget the last load's.
			Scanners.Settlement.Reset();
			Scanners.World.Reset();
			Scanners.Settlement.RegisterInput();
			Scanners.World.RegisterInput();
		}

		public static void RegisterSettings() => ScannerSettings.Register();

		public static void RegisterScreens() { }

		public static void Dispose() {
			ScanBeep.Dispose();
			GladesBackend.Reset();
			ScannerSettings.Reset();
			Scanners.Settlement.Reset();
			Scanners.World.Reset();
		}
	}
}
