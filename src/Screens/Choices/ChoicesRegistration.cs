namespace ATSAccessibility.Screens.Choices {
	/// <summary>Pick screens: blueprints, cornerstones, newcomers, orders and other rewards.</summary>
	internal static class ChoicesRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new BlueprintsScreen());
			ScreenManager.Register(new CornerstonesScreen());
			ScreenManager.Register(new CornerstonesLimitScreen());
			ScreenManager.Register(new NewcomersScreen());
			ScreenManager.Register(new OrdersScreen());
			ScreenManager.Register(new OrderPickScreen());
			ScreenManager.Register(new WildcardScreen());
			ScreenManager.Register(new RewardsPackScreen());
			ScreenManager.Register(new GameResultScreen());
		}

		public static void RegisterInput() { }
		public static void RegisterSettings() { }
	}
}
