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
			SpecialBuilding.Speaker(b, popup, "GameUI_BlackMarketPopup_Npc_Name", "GameUI_BlackMarketPopup_Npc_Title",
				() => GameData.Text("GameUI_BlackMarketPopup_Npc_Dialogue"));
			bool first = true;
			for (int i = 0; i < popup.slots.Count; i++) {
				var slot = popup.slots[i];
				if (!GraphBuilderControls.Shown(slot)) continue;
				string key = "economy:blackmarket:offer:" + i + ":" + slot.offer.startTime;
				var id = ControlId.Referenced(slot.offer, key);
				if (first) b.SetStart(id);
				first = false;
				if (slot.offer.bought) b.AddItem(id, Bought(popup, slot));
				else Offer(b, popup, slot, id, key);
			}

			b.BeginStop("market");
			if (GraphBuilderControls.Shown(popup.amberSpentSlot))
				b.Line("economy:blackmarket:spent", () => GameData.Text("GameUI_BlackMarketPopup_AmberSpent"))
					.WithValue(() => popup.amberSpentSlot.good.amount.ToString())
					.WithDetails(Details.Of(() => popup.amberSpentSlot.good));
			Reroll(b, popup);
			MoveButton.Add(b, popup.moveButton);
			SpecialBuilding.Close(b, popup.closeButton);
		}

		// ---- the offers ----

		private static void Offer(GraphBuilder b, BlackMarketPopup popup, BlackMarketOfferSlot slot, ControlId id, string key) {
			var offer = slot.offer;
			b.BeginGroup(id, GraphNodes.Group(() => SpecialBuilding.Name(offer.good))
				.WithValue(() => offer.good.amount.ToString())
				.WithValue(() => SpecialBuilding.Price(offer.buyPrice))
				.WithValue(() => Rating(offer.buyRating))
				.WithValue(() => Loc.T("economy.blackmarket.on_credit", new { price = SpecialBuilding.Price(offer.creditPrice) }))
				.WithValue(() => Interest(offer.creditRating))
				// Counts down by itself, so it is not a live part.
				.WithValue(() => Loc.T("economy.blackmarket.time_left", new { time = TimeLeft(popup, offer) }), live: false)
				.WithDetails(Details.Of(() => offer.good)));

			var buy = ControlNodes.Button(slot.buyButton, () => GameData.Text("GameUI_BlackMarketPopup_Offer_Buy"))
				.WithValue(() => SpecialBuilding.Price(offer.buyPrice))
				.WithValue(() => Rating(offer.buyRating));
			buy.OnActivate = () => {
				if (SpecialBuilding.Press(slot.buyButton, () => slot.CanBuy() ? null : SpecialBuilding.NotEnough(offer.buyPrice)))
					Tts.Speak(Loc.T("economy.blackmarket.bought", new { good = SpecialBuilding.Price(offer.good) }), interrupt: true);
			};
			b.AddItem(ControlId.Referenced(offer, key + ":buy"), buy);

			// When the loan is due and what happens if it is not paid is the game's tooltip on the
			// button. It is the price of this way of buying, so it is read with the line.
			var credit = ControlNodes.Button(slot.creditButton, () => GameData.Text("GameUI_BlackMarketPopup_Offer_CreditBuy"))
				.WithValue(() => SpecialBuilding.Price(offer.creditPrice))
				.WithValue(() => Interest(offer.creditRating))
				.With(GraphNodes.TooltipPart(slot.GetCreditButtonTooltip));
			credit.OnActivate = () => {
				if (SpecialBuilding.Press(slot.creditButton))
					Tts.Speak(Loc.T("economy.blackmarket.bought_credit", new { good = SpecialBuilding.Price(offer.good) }), interrupt: true);
			};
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
				.WithValue(() => SpecialBuilding.Price(popup.rerollPrice.good))
				.WithValue(cooldown, live: false)
				.OnActivate = () => {
					if (SpecialBuilding.Press(popup.rerollButton, () => cooldown() ?? SpecialBuilding.NotEnough(popup.rerollPrice.good)))
						Tts.Speak(Loc.T("economy.blackmarket.rerolled", new { offers = Offers(popup) }), interrupt: true);
				};
		}

		// The goods now on offer: what the reroll brought.
		private static string Offers(BlackMarketPopup popup) {
			var goods = new List<string>();
			foreach (var offer in popup.blackMarket.state.offers) goods.Add(SpecialBuilding.Price(offer.good));
			return string.Join(", ", goods);
		}
	}

	/// <summary>What the black market, altar and forge windows share.</summary>
	internal static class SpecialBuilding {
		public static string Name(Good good) => MB.Settings.GetGood(good.name).displayName.Text;

		/// <summary>"12 Amber".</summary>
		public static string Price(Good good) => GameData.Amount(good.amount, Name(good));

		/// <summary>Why a price is refused: "Not enough Amber". Null when the storage has it.</summary>
		public static string NotEnough(Good price)
			=> GameMB.StorageService.Main.IsAvailable(price) ? null : NotEnough(Name(price));

		public static string NotEnough(string what) => Loc.T("economy.building.not_enough", new { what });

		/// <summary>Click a control. When it cannot be used, say why, or "Unavailable" when
		/// <paramref name="refusal"/> has no reason to give (a tutorial lock). Answers whether the
		/// click was taken.</summary>
		public static bool Press(Component control, Func<string> refusal = null) {
			string why = ATSAccessibility.UI.Controls.Press.CanPress(control) ? null : refusal?.Invoke();
			if (why != null) {
				Tts.Speak(why, interrupt: true);
				return false;
			}
			if (ATSAccessibility.UI.Controls.Press.Left(control)) return true;
			ControlNodes.Refuse();
			return false;
		}

		/// <summary>Who speaks in the window and what they say, as one line. The window has no
		/// field for the name and title, so they are read by the game's own text keys. Space reads
		/// the window's help icon, which is the child of its content the game calls "Info", where
		/// there is one.</summary>
		public static void Speaker(GraphBuilder b, Popup popup, string gameName, string gameTitle, Func<string> says) {
			var node = b.Line("economy:building:speaker", () => Loc.T("economy.building.speaker",
				new { name = GameData.Text(gameName), title = GameData.Text(gameTitle), text = says() }));
			var info = popup.content.Find("Info");
			if (info != null) node.WithDetails(Details.OfControl(info));
		}

		/// <summary>The window's close cross, which has no text of its own.</summary>
		public static void Close(GraphBuilder b, Component button)
			=> b.Button(button, () => ControlLabels.Of(button) ?? Loc.T("common.action.close"));
	}
}
