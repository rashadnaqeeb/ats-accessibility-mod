using System;
using ATSAccessibility.Input;
using ATSAccessibility.Map;
using ATSAccessibility.Map.Tools;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using Eremite;
using Eremite.View.HUD;
using Eremite.View.Popups.Recipes;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// Straight from the map into a part of the HUD, the old mod's Shift and letter keys:
	/// Shift+S the status stop, Shift+V the species (resolve, free workers),
	/// Shift+G the goods in storage.
	/// Shift+O, Shift+R, Shift+T, Shift+C, Shift+Y and Shift+P press the HUD's own Orders, Recipes,
	/// Trends, Consumption, Trade routes and Payments buttons. A greyed one says why.
	/// </summary>
	internal static class HudShortcuts {
		public static void RegisterInput() {
			Register("status", "settlement.bind.go.status", Key.S, () => Navigation.FocusStop(StatusStop.Key));
			Register("species", "settlement.bind.go.species", Key.V, Species);
			Register("goods", "settlement.bind.go.goods", Key.G, () => {
				var hud = HudViews.Get<GoodsHUD>();
				if (hud == null || !GraphBuilderControls.Shown(hud)) ControlNodes.Refuse();
				else Navigation.FocusStop(GoodsStop.Key);
			});
			Register("orders", "settlement.bind.go.orders", Key.O, () => {
				var window = HudViews.Control<OrdersPopupButton>();
				// The game shows the button only once an order has started (or orders are locked).
				var orders = GameMB.OrdersService;
				if (!orders.WasAnyOrderStarted() && !orders.AreOrdersLocked()) ControlNodes.Refuse(() => Loc.T("settlement.windows.no_orders"));
				else Open(window != null ? window.button : null, () => WindowsStop.Refusal(window));
			});
			Register("recipes", "settlement.bind.go.recipes", Key.R, () => {
				var window = HudViews.Control<RecipesPopupButton>();
				Open(window != null ? window.button : null);
			});
			Register("consumption", "settlement.bind.go.consumption", Key.C, () => {
				var window = HudViews.Control<ConsumptionPopupButton>();
				Open(window != null ? window.button : null, () => WindowsStop.Refusal(window));
			});
			Register("trends", "settlement.bind.go.trends", Key.T, () => {
				var window = HudViews.Control<TrendsPopupButton>();
				Open(window != null ? window.button : null);
			});
			Register("routes", "settlement.bind.go.routes", Key.Y, () => {
				var window = HudViews.Control<TradeRoutesPopupButton>();
				Open(window != null ? window.button : null, () => WindowsStop.Refusal(window));
			});
			Register("payments", "settlement.bind.go.payments", Key.P, () => {
				var window = HudViews.Control<PaymentsPopupButton>();
				Open(window != null ? window.button : null);
			});
		}

		private static void Register(string name, string labelKey, Key key, Action go)
			=> SettlementMap.Keys.Register("settlement.go." + name, labelKey, () => {
				if (!SettlementMap.Loaded) return;
				// What the focus lands on is spoken queued: the key cuts off what came before it.
				Tts.Stop();
				TypedText.SpendKey(); // its letter must not start a search where the focus lands
				go();
			}).AddBinding(key, shift: true);

		private static void Species() {
			var hud = HudViews.Get<RacesHUD>();
			if (hud == null || !GraphBuilderControls.Shown(hud)) ControlNodes.Refuse();
			else Navigation.FocusStop(SpeciesStop.Key);
		}

		// The player's Shift is part of the key, not of the click. A button the game shows greyed
		// says why, as it does in the HUD's row (WindowsStop).
		private static void Open(Component button, Func<string> reason = null) {
			bool pressed = false;
			bool shown = GraphBuilderControls.Shown(button);
			if (shown) HeldModifiers.WithoutMore(() => pressed = Press.Left(button));
			if (pressed) return;
			if (shown && reason != null) ControlNodes.Refuse(reason);
			else ControlNodes.Refuse();
		}
	}
}
