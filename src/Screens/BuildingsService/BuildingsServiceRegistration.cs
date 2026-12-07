namespace ATSAccessibility.Screens.BuildingsService {
	/// <summary>The panels of the warehouse, shrines, service buildings, houses, the poro, the
	/// hydrant and the fishing hut. They add sections to the one building screen.</summary>
	internal static class BuildingsServiceRegistration {
		public static void RegisterScreens() {
			ServiceLayouts.Register();
			StorageLayout.Register();
		}
		public static void RegisterInput() { }
		public static void RegisterSettings() { }
	}
}
