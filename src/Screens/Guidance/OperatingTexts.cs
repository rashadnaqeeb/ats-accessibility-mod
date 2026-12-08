using ATSAccessibility.Input;
using ATSAccessibility.Map;
using ATSAccessibility.Map.Tools;
using Eremite.Model;
using Eremite.Services.Monitors;

namespace ATSAccessibility.Screens.Guidance {
	/// <summary>
	/// The mod's own texts in place of those of the game's that explain the mouse or a key the mod
	/// replaces ("Select the axe icon ... and drag the pointer over the trees"). Each keeps what the
	/// game's text teaches and gives the mod's way only, with the keys as the player has them set.
	/// The tutorial bubble's are in <see cref="TutorialGuide"/>.
	/// </summary>
	internal static class OperatingTexts {
		/// <summary>An alert's description. Known by the monitor that raised it, the object its click
		/// handler belongs to.</summary>
		public static string Alert(MonitorAlert alert) {
			switch (alert.clickCallback?.Target) {
				case NoTreesMarkedMonitor _: return Loc.T("guidance.alert.no_trees_marked", new { mark = InputManager.KeyOf(TreeMarking.ToggleKey) });
				case TooManyTreesMarkedMonitor _: return Loc.T("guidance.alert.too_many_trees_marked", new { mark = InputManager.KeyOf(TreeMarking.ToggleKey) });
				case NewOrdersMonitor _: return Loc.T("guidance.alert.new_orders", new { open = InputManager.KeyOf("settlement.go.orders") });
				case NoBuildersMonitor _: return Loc.T("guidance.alert.no_builders", new { remove = InputManager.KeyOf("ui.secondary") });
				case ReputationRewardsMonitor _: return Loc.T("guidance.alert.blueprint", new { next = Next, press = Press, stop = Waiting });
				case SeasonRewardsMonitor _: return Loc.T("guidance.alert.cornerstone", new { next = Next, press = Press, stop = Waiting });
				case DeadlyHostilityMonitor _:
					return Loc.T("guidance.alert.hostility", new { go = InputManager.KeyOf("settlement.go.status"), details = InputManager.KeyOf("ui.details") });
				default: return alert.description;
			}
		}

		/// <summary>A good's description. One explains the mouse: the Scrolls of the first tutorial,
		/// which the player is to change for another good in a glade event.</summary>
		public static string Good(GoodModel good)
			=> good.description != null && good.description.key == "Good_ScrollsTutorial_Desc"
				? Loc.T("guidance.good.scrolls", new { press = Press }) : good.Description;

		internal static string Next => InputManager.KeyOf("ui.next");
		internal static string Press => InputManager.KeyOf("ui.activate");
		internal static string Waiting => Loc.T("settlement.waiting.name");
	}
}
