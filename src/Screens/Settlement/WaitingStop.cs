using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings.View;
using Eremite.Trade.Controller;
using Eremite.Trade.View;
using Eremite.View.HUD;
using Eremite.View.HUD.Orders;
using Eremite.View.HUD.Reputation;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// The HUD's second stop: what the game is holding for the player. Each line is the game's own
	/// indicator or button, present only while the game shows it and something waits behind it:
	/// blueprints to pick, a cornerstone to pick, newcomers at the gate, orders to pick, orders
	/// ready to hand in, trade routes to collect or to start, a trader, the Forsaken Altar. Enter presses the game's control, which opens
	/// the game's popup. With nothing waiting the stop declares nothing and is not in the Tab order.
	/// </summary>
	internal static class WaitingStop {
		public const string Key = "waiting";

		public static void Build(GraphBuilder b) {
			b.PushContext(Loc.T("settlement.waiting.name"));

			// Blueprints: the reputation reward button, whose content the game switches on while
			// there is a pick. An asterisk on it means picks an effect gave, counted with the rest.
			var blueprints = HudViews.Get<ReputationRewardButton>();
			if (blueprints != null && blueprints.content.activeInHierarchy)
				b.Button(blueprints.button, () => Loc.T("settlement.waiting.blueprints", new {
					count = GameMB.ReputationRewardsService.RewardsToCollect.Value + GameMB.EffectsService.GetUnregularBlueprintPicksLeft(),
				}));

			// Cornerstones: the game shows this button only while a pick waits.
			var cornerstones = HudViews.Control<SeasonRewardsButton>();
			if (cornerstones != null)
				b.Button(cornerstones.button, () => Loc.T("settlement.waiting.cornerstones", new { count = GameMB.StateService.Cornerstones.currentPicks.Count }));

			// Newcomers: the button stays on the HUD between visits, greyed out; it is live only
			// while a group waits.
			var newcomers = HudViews.Control<NewcomersPopupButton>();
			if (newcomers != null && GameMB.NewcomersService.AreNewcomersWaitning())
				b.Button(newcomers.button, () => Loc.T("settlement.waiting.newcomers"));

			Orders(b);

			var routes = HudViews.Control<TradeRoutesPopupButton>();
			if (routes != null && GraphBuilderControls.Shown(routes.button) && GameMB.TradeRoutesService.CountRoutesToCollect() > 0)
				// The same button is a line of the "windows" stop: this one has a key of its own.
				b.AddItem(ControlId.Referenced(routes, "settlement:waiting:routes"), ControlNodes.Button(routes.button,
					() => Loc.T("settlement.waiting.routes", new { count = GameMB.TradeRoutesService.CountRoutesToCollect() })));
			// Routes that can start: while the button's own counter shows them.
			if (routes != null && GraphBuilderControls.Shown(routes.button) && GraphBuilderControls.Shown(routes.toStartCounter))
				b.AddItem(ControlId.Referenced(routes, "settlement:waiting:routes_start"), ControlNodes.Button(routes.button,
					() => Loc.T("settlement.waiting.routes_start", new { count = routes.toStartCounter.text })));

			// A trader in the village: the marker the game puts on the screen's edge. Its click
			// opens the trading post, its right click puts the marker away.
			var traders = HudViews.Get<TraderIndicatorController>();
			if (traders != null)
				foreach (TraderIndicator indicator in traders.indicators) {
					if (!GraphBuilderControls.Shown(indicator) || indicator.trader == null || indicator.visit == null) continue;
					b.AddItem(HudViews.Shown("settlement:waiting:trader", indicator.visit),
						ControlNodes.Button(indicator.button, () => Loc.T("settlement.waiting.trader", new { name = indicator.trader.displayName.Text }))
							.WithThing(() => indicator.visit));
				}

			// A pick at the Forsaken Altar, open only while the storm lasts: the same kind of marker.
			// Its click opens the altar.
			var altar = HudViews.Get<AltarIndicator>();
			if (altar != null && GraphBuilderControls.Shown(altar) && GameMB.AltarService.HasActivePick())
				b.Button(altar.button, () => Loc.T("settlement.waiting.altar", new { altar = GameData.Text("Building_Altar_Name"), time = StatusStop.Duration(GameMB.CalendarService.GetTimeTillNextSeasonChange()) }));

			b.PopContext();
		}

		// Orders the player has still to choose open the orders window. An order that is ready is
		// handed in with the Deliver button the HUD's tracked order shows; one that is ready but not
		// tracked has no button on the HUD, so that line opens the window as well.
		private static void Orders(GraphBuilder b) {
			var orders = GameMB.OrdersService;
			var window = HudViews.Control<OrdersPopupButton>();
			bool windowShown = window != null && GraphBuilderControls.Shown(window.button) && !orders.AreOrdersLocked();
			// The orders button is a line of the "windows" stop too: these have keys of their own.
			if (windowShown && orders.CountUnpickedOrders() > 0)
				b.AddItem(ControlId.Referenced(window, "settlement:waiting:orders"), ControlNodes.Button(window.button,
					() => Loc.T("settlement.waiting.orders", new { count = GameMB.OrdersService.CountUnpickedOrders() })));

			bool delivering = false;
			var hud = HudViews.Get<OrdersHUD>();
			if (hud != null)
				foreach (OrderHUDSlot slot in hud.slots) {
					if (!GraphBuilderControls.Shown(slot) || !GraphBuilderControls.Shown(slot.deliverButton) || slot.state == null) continue;
					delivering = true;
					b.AddItem(HudViews.Shown("settlement:waiting:deliver", slot.state),
						ControlNodes.Button(slot.deliverButton, () => Loc.T("settlement.waiting.deliver", new { order = slot.nameText.text }))
							.WithResult(() => slot.nameText.text, order => Loc.T("settlement.waiting.delivered", new { order }))
							.WithThing(() => slot.state));
				}
			if (!delivering && windowShown && orders.IsAnyOrderReadyToComplete())
				b.AddItem(ControlId.Referenced(window, "settlement:waiting:ready"), ControlNodes.Button(window.button,
					() => Loc.T("settlement.waiting.ready")));
		}
	}
}
