using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings;
using Eremite.Buildings.UI.BlackMarkets;
using Eremite.Model;
using Eremite.View.Popups;
using UnityEngine;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// The black market. Two Tab stops: the offers, then the amber spent here, Reroll, moving the
	/// building and Close.
	///
	/// An offer is one line with everything on its card: the good, both prices with their rating,
	/// the time left. Right expands it into its two buttons, Buy and Buy on credit. A bought offer
	/// is a plain line saying so and when the next one comes.
	///
	/// The game keeps one state object per offer and writes the next offer into it when the old one
	/// runs out or is rerolled. An offer is therefore known by that object and its start time: when
	/// it is replaced under the focus, its lines go away and focus lands on the new offer's line,
	/// which is read. Enter never buys something the player has not heard.
	/// </summary>
	public sealed class BlackMarketScreen: PopupScreen<BlackMarketPopup> {
		public BlackMarketScreen() : base(close: p => p.closeButton) { }

		protected override string Title(BlackMarketPopup popup) => popup.blackMarket.BuildingModel.displayName.Text;

		protected override void Build(GraphBuilder b, BlackMarketPopup popup) {
			b.BeginStop("offers");
			b.Dialogue(popup, "Dialogue With Title");
			for (int i = 0; i < popup.slots.Count; i++) {
				var slot = popup.slots[i];
				if (!GraphBuilderControls.Shown(slot)) continue;
				string key = OfferKey(i, slot);
				var id = ControlId.Referenced(slot.offer, key);
				if (slot.offer.bought) b.AddItem(id, Bought(popup, slot));
				else Offer(b, popup, slot, id, key);
			}

			b.BeginStop("market");
			if (GraphBuilderControls.Shown(popup.amberSpentSlot))
				b.Line("economy:blackmarket:spent", () => GameData.Text("GameUI_BlackMarketPopup_AmberSpent"))
					.WithValue(() => popup.amberSpentSlot.good.amount.ToString())
					.WithDetails(Details.Of(() => popup.amberSpentSlot.good));
			Reroll(b, popup);
			b.Move(popup.moveButton);
			b.Close(popup.closeButton);
		}

		// ---- the offers ----

		private static void Offer(GraphBuilder b, BlackMarketPopup popup, BlackMarketOfferSlot slot, ControlId id, string key) {
			var offer = slot.offer;
			b.BeginGroup(id, GraphNodes.Group(() => Spoken.GoodName(offer.good))
				.WithValue(() => offer.good.amount.ToString())
				.WithValue(() => Spoken.Good(offer.buyPrice))
				.WithValue(() => Rating(offer.buyRating))
				.WithValue(() => Loc.T("economy.blackmarket.on_credit", new { price = Spoken.Good(offer.creditPrice) }))
				.WithValue(() => Interest(offer.creditRating))
				// Counts down by itself, so it is not a live part.
				.WithValue(() => Loc.T("economy.blackmarket.time_left", new { time = TimeLeft(popup, offer) }), live: false)
				.WithDetails(Details.Of(() => offer.good)));

			var buy = ControlNodes.Button(slot.buyButton, () => GameData.Text("GameUI_BlackMarketPopup_Offer_Buy"))
				.WithValue(() => Spoken.Good(offer.buyPrice))
				.WithValue(() => Rating(offer.buyRating))
				.WithResult(() => Loc.T("economy.blackmarket.bought", new { good = Spoken.Good(offer.good) }))
				.WithRefusal(() => slot.CanBuy() ? null : EconomyParts.NotEnough(offer.buyPrice));
			b.AddItem(ControlId.Referenced(offer, key + ":buy"), buy);

			// When the loan is due and what happens if it is not paid is the game's tooltip on the
			// button. It is the price of this way of buying, so it is read with the line.
			var credit = ControlNodes.Button(slot.creditButton, () => GameData.Text("GameUI_BlackMarketPopup_Offer_CreditBuy"))
				.WithValue(() => Spoken.Good(offer.creditPrice))
				.WithValue(() => Interest(offer.creditRating))
				.With(GraphNodes.TooltipPart(slot.GetCreditButtonTooltip))
				.WithResult(() => Loc.T("economy.blackmarket.bought_credit", new { good = Spoken.Good(offer.good) }));
			b.AddItem(ControlId.Referenced(offer, key + ":credit"), credit);
			b.EndGroup();
		}

		private static NodeVtable Bought(BlackMarketPopup popup, BlackMarketOfferSlot slot) {
			var offer = slot.offer;
			return GraphNodes.Text(() => GameData.Text("GameUI_BlackMarketPopup_Offer_Bought"))
				.WithValue(() => Loc.T("economy.blackmarket.next_offer", new { time = TimeLeft(popup, offer) }), live: false);
		}

		private static string TimeLeft(BlackMarketPopup popup, BlackMarketOfferState offer)
			=> GameData.MinSec(popup.blackMarket.GetTimeLeftFor(offer));

		// The coloured mark beside a price. Its tooltip is a whole sentence, read on Space.
		private static string Rating(BlackMarketOfferRating rating) {
			switch (rating) {
				case BlackMarketOfferRating.Good: return Loc.T("economy.blackmarket.deal.good");
				case BlackMarketOfferRating.Regular: return Loc.T("economy.blackmarket.deal.fair");
				default: return Loc.T("economy.blackmarket.deal.bad");
			}
		}

		// The same mark beside the credit price rates the interest, not the price.
		private static string Interest(BlackMarketOfferRating rating) {
			switch (rating) {
				case BlackMarketOfferRating.Good: return Loc.T("economy.blackmarket.interest.low");
				case BlackMarketOfferRating.Regular: return Loc.T("economy.blackmarket.interest.fair");
				default: return Loc.T("economy.blackmarket.interest.high");
			}
		}

		// ---- reroll ----

		// While the reroll cools down the game writes the timer over the button's name.
		private static void Reroll(GraphBuilder b, BlackMarketPopup popup) {
			Func<string> cooldown = () => popup.blackMarket.IsRerollOnCooldown()
				? Loc.T("economy.blackmarket.reroll_wait", new { time = GameData.MinSec(popup.GetTimeToRerollLeft()) })
				: null;
			b.Button(popup.rerollButton, () => GameData.Text("GameUI_ReputationRewardPopup_RerollButton"))
				.WithValue(() => Spoken.Good(popup.rerollPrice.good))
				.WithValue(cooldown, live: false)
				.WithResult(() => Loc.T("economy.blackmarket.rerolled", new { offers = Offers(popup) }))
				.ThenFocusId(() => First(popup))
				.WithRefusal(() => cooldown() ?? EconomyParts.NotEnough(popup.rerollPrice.good));
		}

		private static string OfferKey(int index, BlackMarketOfferSlot slot) => "economy:blackmarket:offer:" + index + ":" + slot.offer.startTime;

		private static ControlId First(BlackMarketPopup popup) {
			for (int i = 0; i < popup.slots.Count; i++)
				if (GraphBuilderControls.Shown(popup.slots[i])) return ControlId.Structural(OfferKey(i, popup.slots[i]));
			return null;
		}

		// The goods now on offer: what the reroll brought.
		private static string Offers(BlackMarketPopup popup) {
			var goods = new List<string>();
			foreach (var offer in popup.blackMarket.state.offers) goods.Add(Spoken.Good(offer.good));
			return string.Join(", ", goods);
		}
	}
}
