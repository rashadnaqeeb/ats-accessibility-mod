using Eremite.WorldMap.UI;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>The citadel and everything outside a settlement that is the player's progress:
	/// upgrades, deeds, history, profiles, the daily and training expeditions, the Queen's Hand
	/// trial.</summary>
	internal static class MetaRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new CitadelScreen());
			ScreenManager.Register(new HomeScreen());
			ScreenManager.Register(new GenderPickScreen());
			ScreenManager.Register(new CapitalUpgradesScreen());
			ScreenManager.Register(new DeedsScreen());
			ScreenManager.Register(new HistoryScreen());
			ScreenManager.Register(new LevelUpScreen());
			ScreenManager.Register(new RewardsScreen());

			ScreenManager.Register(new ProfilesScreen());
			ScreenManager.Register(new DailyScreen());
			ScreenManager.Register(new TrainingScreen());
			ScreenManager.Register(new LayoutsScreen());

			// The Queen's Hand trial. Its contract is a text with Accept and Decline, and the game
			// refuses Escape there.
			ScreenManager.Register(new PopupScreen<IronmanContractPopup>());
			ScreenManager.Register(new IronmanUpgradesScreen());
			ScreenManager.Register(new IronmanResultScreen());
			ScreenManager.Register(new IronmanCutsceneScreen());
		}

		public static void RegisterInput() { }
		public static void RegisterSettings() { }
	}
}
