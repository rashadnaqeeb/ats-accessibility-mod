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
	/// Shift+G the goods in storage, Shift+W the woodcutters button, Shift+M the forest mysteries
	/// (opened).
	/// Shift+O, Shift+R, Shift+T, Shift+C, Shift+Y and Shift+P press the HUD's own Orders, Recipes,
	/// Trends, Consumption, Trade routes and Payments buttons. A greyed one says why.
	/// </summary>
	internal static class HudShortcuts {
		public static void RegisterInput() {
			Register("status", "settlement.bind.go.status", Key.S, () => Navigation.FocusStop(StatusStop.Key));
			Register("species", "settlement.bind.go.species", Key.V, Species);
			Register("goods", "settlement.bind.go.goods", Key.G, () => {
				var hud = HudViews.Get<GoodsHUD>();
				if (hud == null || !GraphBuilderControls.Shown(hud)) Unavailable("settlement.goods.name");
				else Navigation.FocusStop(GoodsStop.Key);
			});
			Register("woodcutters", "settlement.bind.go.woodcutters", Key.W, () => {
				if (!StatusStop.GoToWoodcutters()) Unavailable("settlement.go.woodcutters");
			});
			Register("mysteries", "settlement.bind.go.mysteries", Key.M, () => {
				if (!StatusStop.GoToMysteries()) Unavailable("settlement.status.mysteries");
			});
			Register("orders", "settlement.bind.go.orders", Key.O, () => {
				var window = HudViews.Control<OrdersPopupButton>();
				// The game shows the button only once an order has started (or orders are locked).
				var orders = GameMB.OrdersService;
				if (!orders.WasAnyOrderStarted() && !orders.AreOrdersLocked()) ControlNodes.Refuse(() => Loc.T("settlement.windows.no_orders"));
				else Open(window != null ? window.button : null, "settlement.windows.orders", () => WindowsStop.Refusal(window));
			});
			Register("recipes", "settlement.bind.go.recipes", Key.R, () => {
				var window = HudViews.Control<RecipesPopupButton>();
				Open(window != null ? window.button : null, "settlement.windows.recipes");
			});
			Register("consumption", "settlement.bind.go.consumption", Key.C, () => {
				var window = HudViews.Control<ConsumptionPopupButton>();
				Open(window != null ? window.button : null, "settlement.windows.consumption", () => WindowsStop.Refusal(window));
			});
			Register("trends", "settlement.bind.go.trends", Key.T, () => {
				var window = HudViews.Control<TrendsPopupButton>();
				Open(window != null ? window.button : null, "settlement.windows.trends");
			});
			Register("routes", "settlement.bind.go.routes", Key.Y, () => {
				var window = HudViews.Control<TradeRoutesPopupButton>();
				Open(window != null ? window.button : null, "settlement.windows.routes", () => WindowsStop.Refusal(window));
			});
			Register("payments", "settlement.bind.go.payments", Key.P, () => {
				var window = HudViews.Control<PaymentsPopupButton>();
				Open(window != null ? window.button : null, "settlement.windows.payments");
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
			if (hud == null || !GraphBuilderControls.Shown(hud)) Unavailable("settlement.species.name");
			else Navigation.FocusStop(SpeciesStop.Key);
		}

		// The player's Shift is part of the key, not of the click. A button the game shows greyed
		// says why, as it does in the HUD's row (WindowsStop); with no reason, or no button, the key
		// names what it opens: "Consumption unavailable".
		private static void Open(Component button, string nameKey, Func<string> reason = null) {
			bool pressed = false;
			bool shown = GraphBuilderControls.Shown(button);
			if (shown) HeldModifiers.WithoutMore(() => pressed = Press.Left(button));
			if (pressed) return;
			string why = shown ? reason?.Invoke() : null;
			ControlNodes.Refuse(() => string.IsNullOrEmpty(why) ? Named(nameKey) : why);
		}

		private static void Unavailable(string nameKey) => ControlNodes.Refuse(() => Named(nameKey));

		// loc-used: settlement.goods.name, settlement.species.name, settlement.go.woodcutters, settlement.status.mysteries, settlement.windows.orders, settlement.windows.recipes,
		// settlement.windows.consumption, settlement.windows.trends, settlement.windows.routes, settlement.windows.payments
		private static string Named(string nameKey) => Loc.T("settlement.go.unavailable", new { name = Loc.T(nameKey) });
	}
}
