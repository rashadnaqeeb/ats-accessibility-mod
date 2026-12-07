using Eremite.Narration.UI;
using Eremite.WorldMap.UI;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>The citadel and everything outside a settlement that is the player's progress:
	/// upgrades, deeds, history, profiles, the daily and training expeditions, the Queen's Hand
	/// trial.</summary>
	internal static class MetaRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new CitadelScreen());
			ScreenManager.Register(new HomeScreen());
			// "Nephew" or "Niece", asked before the first visit home.
			ScreenManager.Register(new PopupScreen<GenderPickPopup>(title: p => PopupScreens.Header(p, "Title"), close: p => p.hideButton));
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
			ScreenManager.Register(new PopupScreen<IronmanContractPopup>(title: p => PopupScreens.Header(p, "Title")));
			ScreenManager.Register(new IronmanUpgradesScreen());
			ScreenManager.Register(new IronmanResultScreen());
			ScreenManager.Register(new IronmanCutsceneScreen());
			IronmanEnding.Register();
		}

		public static void RegisterInput() { }
		public static void RegisterSettings() { }
	}
}
