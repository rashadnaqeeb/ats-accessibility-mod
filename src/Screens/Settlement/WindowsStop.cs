using System;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.View;
using Eremite.View.HUD;
using Eremite.View.HUD.Monitors;
using Eremite.View.Popups.Recipes;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// The HUD's last stop: the game's row of buttons that open its windows (ControlHUD), in the
	/// game's order, each present while the game shows it: orders, recipes, trade routes,
	/// consumption, payments, trends, the game menu. Enter clicks the button. A button the game
	/// has greyed out says "disabled", and Space reads its tooltip, which says why.
	///
	/// The buttons that only appear when something waits (cornerstones, newcomers) are in the
	/// "waiting" stop and not repeated here. The HUD has no button for the trader: the trader's
	/// window opens from the trading post, from the marker of a trader in the village (also in
	/// "waiting") and from the top menu of every window opened here.
	///
	/// Under the buttons is the HUD's "Read more" list, when the game shows one: encyclopedia
	/// topics it suggests. Enter opens the topic, Backspace dismisses it.
	/// </summary>
	internal static class WindowsStop {
		public const string Key = "windows";

		public static void Build(GraphBuilder b) {
			b.PushContext(Loc.T("settlement.windows.name"));
			var row = HudViews.Get<ControlHUD>();
			if (row != null && GraphBuilderControls.Shown(row))
				foreach (SimpleLayoutsElement element in row.buttons)
					if (GraphBuilderControls.Shown(element)) Window(b, element);
			b.PopContext();

			var topics = HudViews.Get<TopicsHUD>();
			if (topics != null && GraphBuilderControls.Shown(topics)) {
				bool open = false;
				foreach (TopicsHUDSlot slot in topics.slots) {
					if (!GraphBuilderControls.Shown(slot) || slot.topic == null) continue;
					if (!open) {
						b.PushContext(HeaderOf(topics) ?? Loc.T("settlement.windows.topics"), Loc.T("common.role.list"));
						open = true;
					}
					b.AddItem(HudViews.Shown("settlement:windows:topic", slot.topic), ControlNodes.Button(slot.button, () => slot.contentText.text));
				}
				if (open) b.PopContext();
			}
		}

		// The list's own title ("Read More:").
		private static string HeaderOf(TopicsHUD topics) {
			var text = topics.header != null ? topics.header.GetComponentInChildren<TMP_Text>() : null;
			return text != null && !string.IsNullOrWhiteSpace(text.text) ? TextUtil.WithoutColon(text.text.Trim()) : null;
		}

		// One button of the row. Each is a small view class of its own that holds the Button; the
		// buttons are pictures, so each gets its name here.
		private static void Window(GraphBuilder b, SimpleLayoutsElement element) {
			if (element.TryGetComponent(out OrdersPopupButton orders))
				b.Button(orders.button, () => Loc.T("settlement.windows.orders"));
			else if (element.TryGetComponent(out RecipesPopupButton recipes))
				b.Button(recipes.button, () => Loc.T("settlement.windows.recipes"));
			else if (element.TryGetComponent(out TradeRoutesPopupButton routes))
				b.Button(routes.button, () => Loc.T("settlement.windows.routes"))
					// The two counters on the button: routes to collect and routes that can start.
					.With(Counter(routes.toCollectCounter, "settlement.windows.routes.collect"))
					.With(Counter(routes.toStartCounter, "settlement.windows.routes.start"))
					.WithRefusal(routes.GetTooltipDesc);
			else if (element.TryGetComponent(out ConsumptionPopupButton consumption))
				b.Button(consumption.button, () => Loc.T("settlement.windows.consumption"))
					.WithRefusal(() => consumption.IsUnlocked() ? null : consumption.GetTooltipDesc());
			else if (element.TryGetComponent(out PaymentsPopupButton payments))
				b.Button(payments.button, () => Loc.T("settlement.windows.payments"))
					.WithValue(() => GameMB.StateService.Effects.payments.Count.ToString(), live: false);
			else if (element.TryGetComponent(out TrendsPopupButton trends))
				b.Button(trends.button, () => Loc.T("settlement.windows.trends"));
			else if (element.TryGetComponent(out GameMenuButton menu))
				b.Button(menu.button, () => Loc.T("settlement.windows.menu"));
			else if (element.TryGetComponent(out SeasonRewardsButton _) || element.TryGetComponent(out NewcomersPopupButton _))
				return; // in the "waiting" stop
			else {
				// A button this mod does not know: offered under the name its tooltip gives it.
				var button = element.GetComponentInChildren<UnityEngine.UI.Button>();
				if (button == null) return;
				string name = Details.NameOfControl(button);
				if (!string.IsNullOrWhiteSpace(name)) b.Button(button, () => Details.NameOfControl(button));
			}
		}

		// loc-used: settlement.windows.routes.collect, settlement.windows.routes.start
		private static NodeAnnouncement Counter(TMP_Text counter, string textKey)
			=> new NodeAnnouncement(() => counter != null && GraphBuilderControls.Shown(counter)
				? Loc.T(textKey, new { count = counter.text }) : null);
	}
}
