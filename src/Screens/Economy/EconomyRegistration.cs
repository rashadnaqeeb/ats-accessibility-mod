namespace ATSAccessibility.Screens.Economy {
	/// <summary>Goods, trade, trade routes, recipes, consumption and payments windows.</summary>
	internal static class EconomyRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new TraderScreen());
			ScreenManager.Register(new BlackMarketScreen());
			ScreenManager.Register(new AltarScreen());
			ScreenManager.Register(new ForgeScreen());
		}
		public static void RegisterInput() { }
		public static void RegisterSettings() { }
	}
}
