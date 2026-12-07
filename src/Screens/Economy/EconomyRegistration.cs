namespace ATSAccessibility.Screens.Economy {
	/// <summary>Goods, trade, trade routes, recipes, consumption and payments windows.</summary>
	internal static class EconomyRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new TraderScreen());
			// The question before an assault is a message with two buttons; Escape is Cancel.
			ScreenManager.Register(new PopupScreen<Eremite.Buildings.UI.Trade.TraderAssaultPopup>(titleKey: "economy.assault.title", close: p => p.cancelButton));
			ScreenManager.Register(new TraderAssaultResultScreen());
			ScreenManager.Register(new TradeRoutesScreen());
			ScreenManager.Register(new ConsumptionScreen());
			ScreenManager.Register(new TrendsScreen());
			ScreenManager.Register(new ResolveScreen());
			ScreenManager.Register(new BlackMarketScreen());
			ScreenManager.Register(new AltarScreen());
			ScreenManager.Register(new ForgeScreen());
			ScreenManager.Register(new RecipesScreen());
			ScreenManager.Register(new PaymentsScreen());
		}
		public static void RegisterInput() { }
		public static void RegisterSettings() { }
	}
}
