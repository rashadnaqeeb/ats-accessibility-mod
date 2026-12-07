using System;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Model;
using Eremite.Model.State;
using Eremite.View.HUD;
using Eremite.View.HUD.TradeRoutes;
using UnityEngine;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// The trade routes window, one Tab stop per block: the routes in progress, the offers grouped
	/// by town, the towns, Close, and the goods in storage.
	///
	/// A route is one line; once it is finished Enter presses its Collect button. An offer is one
	/// line that Enter accepts with its own button; Right expands it to its amount, which the
	/// slot's less and more buttons change. A town is a line with its standing, and under it the
	/// button that buys one more offer there.
	///
	/// The popup reuses its slots by position whenever an offer is accepted or a route collected,
	/// so offers and routes are known by their state objects and find the slot showing them at the
	/// moment of speaking. The towns are fixed while the window is open.
	/// </summary>
	public sealed class TradeRoutesScreen: PopupScreen<TradeRoutesPopup> {
		public TradeRoutesScreen() : base(close: p => p.hideButton) { }

		protected override string Title(TradeRoutesPopup popup) => GameData.Text("GameUI_TraderPanel_TradeRoutesPanel");

		public override bool IsPlayerWindow => true;

		public override object InitialFocusStop => "routes";

		protected override void Build(GraphBuilder b, TradeRoutesPopup popup) {
			b.Windows<TradeRoutesPopupButton>(popup);
			b.BeginStop("routes");
			b.Text(popup.activeRoutesHeader);
			foreach (var slot in popup.activeSlots)
				if (Showing(slot)) Route(b, popup, slot);
			b.Toggle(popup.autoCollectToggle);

			Offers(b, popup);

			b.BeginStop("towns").PushContext(GameData.Text("GameUI_TradeRoutesPopup_TownsHeader"), Loc.T("common.role.list"));
			foreach (var slot in popup.townsSlots)
				if (GraphBuilderControls.Shown(slot)) Town(b, slot);
			b.PopContext();

			b.BeginStop("buttons");
			b.Close(popup.hideButton);

			Storage(b, popup);
		}

		// ---- shared ----

		private static string NameOf(Good good) => Spoken.GoodName(good);

		// "Planks 20 for 12 Amber": what a route or an offer sells and what it pays.
		private static string Sale(Good good, Good price) => Loc.T("economy.routes.sale", new {
			good = NameOf(good), amount = good.amount, price = price.amount, currency = NameOf(price) });

		// ---- routes in progress ----

		// A collected route's slot stays up for a second to play its animation.
		private static bool Showing(ActiveRouteSlot slot) => GraphBuilderControls.Shown(slot) && !slot.IsAnimating;

		private static ActiveRouteSlot Find(TradeRoutesPopup popup, RouteState state) {
			foreach (var slot in popup.activeSlots)
				if (Showing(slot) && slot.state == state) return slot;
			return null;
		}

		private static bool Finished(ActiveRouteSlot slot) => slot != null && GraphBuilderControls.Shown(slot.collectButton);

		// The time left ticks, so it is in the label, which is not watched; finishing is a live value.
		private static void Route(GraphBuilder b, TradeRoutesPopup popup, ActiveRouteSlot slot) {
			var state = slot.state;
			var node = GraphNodes.Text(() => {
				var live = Find(popup, state);
				string sale = Sale(state.good, state.price);
				return live == null || Finished(live) ? sale : Loc.T("economy.routes.active", new { sale, time = live.counter.text });
			});
			node.WithValue(() => Finished(Find(popup, state)) ? Loc.T("economy.routes.finished") : null)
				.WithValue(() => TradeRouteTexts.TownName(state.townName, state.hasStaticName), live: false)
				.WithDetails(Details.OfControl(slot));
			node.LandGroup = "routes"; // after collecting one, focus goes to the next
			if (Finished(slot))
				node.PressingOr(() => Find(popup, state)?.collectButton, null,
					() => Loc.T("economy.routes.collected", new { amount = state.price.amount, currency = NameOf(state.price) }));
			else {
				// Enter on a route still on its way: nothing to collect yet, and the line says how long.
				var line = node.Announcements[0].Text;
				node.OnActivate = () => Tts.Speak(line(), interrupt: true);
			}
			b.AddItem(ControlId.ForObject(state), node);
		}

		// ---- offers ----

		private static void Offers(GraphBuilder b, TradeRoutesPopup popup) {
			b.BeginStop("offers").PushContext(GameData.Text("GameUI_TradeRoutesPopup_RoutesHeader"), Loc.T("common.role.list"));
			// First, so focus has a line to fall back to when the filter empties the list.
			b.Toggle(popup.onlyAvailableToggle);
			TownOfferState previous = null;
			foreach (var slot in popup.offersSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var state = slot.state;
				if (previous == null || previous.townId != state.townId) {
					if (previous != null) b.PopContext();
					b.PushContext(state.hasStaticName ? GameData.Text(state.townName) : state.townName, Loc.T("common.role.list"));
				}
				previous = state;
				if (state.accpeted) Accepted(b, state);
				else Offer(b, popup, slot);
			}
			if (previous != null) b.PopContext();
			else b.Line("economy:routes:no_offers", () => Loc.T("economy.routes.no_offers"));
			// The game's note on offers (the "?" under the list): its name as a line, its text on Space.
			var help = popup.onlyAvailableToggle.transform.parent.parent.Find("TooltipTrigger");
			if (help != null && GraphBuilderControls.Shown(help))
				b.Line(help, () => Details.NameOfControl(help)).WithDetails(Details.OfControl(help));
			b.PopContext();
		}

		private static TownOfferSlot Find(TradeRoutesPopup popup, TownOfferState state) {
			foreach (var slot in popup.offersSlots)
				if (GraphBuilderControls.Shown(slot) && slot.state == state) return slot;
			return null;
		}

		private static string Describe(TownOfferSlot slot) => slot == null ? null : Loc.T("economy.routes.offer", new {
			sale = Sale(slot.good.good, slot.price.good), amount = slot.fuel.good.amount, fuel = NameOf(slot.fuel.good), time = slot.timeText.text });

		private static void Offer(GraphBuilder b, TradeRoutesPopup popup, TownOfferSlot slot) {
			var state = slot.state;
			var model = MB.Settings.GetGood(state.good.name);
			Func<string> blocked = () => Find(popup, state)?.GetOfferBlockedReasons();

			var header = GraphNodes.Button(() => Describe(Find(popup, state)), null, () => Press.Usable(Find(popup, state)?.button))
				.PressingOr(() => Find(popup, state)?.button, blocked, () => GameData.Text("GameUI_TradeRoutesPopup_InProgress"));
			header.With(GraphNodes.TooltipPart(blocked)).WithDetails(Details.Of(model));
			header.LandGroup = "offers";
			b.BeginGroup(ControlId.ForObject(state), header);

			var amount = ControlNodes.Stepper(() => Loc.T("common.amount.label"), () => state.amount.ToString(), slot.lessButton, slot.moreButton);
			// A step changes every number of the offer, so it answers with all of them. The
			// stepper's own answer is empty when the game refused the step.
			var stepped = amount.StateText;
			amount.StateText = () => {
				string number = stepped();
				if (string.IsNullOrEmpty(number)) return null;
				string reason = blocked(), offer = Describe(Find(popup, state));
				return string.IsNullOrEmpty(reason)
					? Loc.T("economy.routes.stepped", new { number, offer })
					: Loc.T("economy.routes.stepped_blocked", new { number, reason, offer });
			};
			amount.WithDetails(Details.Of(model));
			b.AddItem(ControlId.Structural((state, "amount")), amount);
			b.EndGroup();
		}

		// The game covers an accepted offer with a sign and no longer fills in its slot's goods, so
		// the good is the state's. Not live: the press that accepted it has said so.
		private static void Accepted(GraphBuilder b, TownOfferState state) {
			var node = GraphNodes.Text(() => Loc.T("economy.routes.good", new { good = NameOf(state.good), amount = GameMB.TradeRoutesService.GetFullGood(state).amount }))
				.WithValue(() => GameData.Text("GameUI_TradeRoutesPopup_InProgress"), live: false)
				.WithDetails(Details.Of(MB.Settings.GetGood(state.good.name)));
			node.LandGroup = "offers";
			b.AddItem(ControlId.ForObject(state), node);
		}

		// ---- towns ----

		// Standing and progress in the words of the town's own tooltip; the slot draws them as a
		// number and a bar.
		private static void Town(GraphBuilder b, TradeTownSlot slot) {
			var state = slot.state;
			var node = GraphNodes.Text(() => slot.nameText.text)
				.WithValue(() => GameData.Text("GameUI_TradeRoutesPopup_TownTooltip_Level_Text",
					GameMB.TradeRoutesService.GetStandingLabelFor(state), state.standingLevel))
				.WithValue(() => state.isMaxStanding
					? GameData.Text("GameUI_TradeRoutesPopup_TownTooltip_Progress_Max")
					: GameData.Text("GameUI_TradeRoutesPopup_TownTooltip_Progress_Text",
						state.currentStandingValue, state.valueForLevelUp, MB.Settings.tradeCurrency.displayName.Text))
				.WithDetails(Details.OfControl(slot));
			b.AddItem(ControlNodes.Id(slot), node);

			var extend = slot.extendButton;
			Func<Good> price = () => GameMB.TradeRoutesService.GetOfferExtendingPrice(state);
			// At the limit the button's tooltip says so, as a sentence; before that, what it costs.
			Func<string> full = () => extend.ReachedMaxOffers() ? extend.GetTooltipDesc().TrimEnd('.') : null;
			b.Button(extend.button, () => extend.GetTooltipHeader())
				.WithValue(() => full() ?? GameData.Amount(price().amount, NameOf(price())))
				.WithDetails(Details.OfControl(extend.tooltipTrigger))
				.WithResult(() => Loc.T("economy.routes.extended"))
				.WithRefusal(() => full() ?? (extend.CanAfford() ? null : EconomyParts.NotEnough(NameOf(price()))));
		}

		// ---- storage ----

		private static void Storage(GraphBuilder b, TradeRoutesPopup popup) {
			b.BeginStop("storage").PushContext(GameData.Text("GameUI_TradeRoutesPopup_StorageHeader"), Loc.T("common.role.list"));
			bool any = false;
			foreach (var slot in popup.storageSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				any = true;
				string good = slot.good.name;
				var model = MB.Settings.GetGood(good);
				b.AddItem(ControlId.Structural("economy:routes:storage:" + good), GraphNodes.Text(() => model.displayName.Text)
					.WithValue(() => Stored(popup, good), live: false).WithDetails(Details.Of(model)));
			}
			if (!any) b.Line("economy:routes:storage:none", () => Loc.T("economy.trade.none"));
			b.PopContext();
		}

		private static string Stored(TradeRoutesPopup popup, string good) {
			foreach (GoodSlot slot in popup.storageSlots)
				if (GraphBuilderControls.Shown(slot) && slot.good.name == good) return slot.good.amount.ToString();
			return null;
		}
	}
}
