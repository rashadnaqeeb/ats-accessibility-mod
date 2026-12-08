using System;
using System.Collections.Generic;
using ATSAccessibility.Map.Scanner;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings.UI.Trade;
using Eremite.Model.Trade;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// A part of the trader's window that a button of it opens, as a child of that window: the
	/// goods to sell, the goods to buy, the perks. Escape goes back to the window.
	/// </summary>
	internal abstract class TraderPartScreen: Screen {
		private readonly string _titleKey;
		protected readonly TraderPanel Panel;

		protected TraderPartScreen(TraderPanel panel, string titleKey) {
			Panel = panel;
			_titleKey = titleKey;
		}

		public override bool IsActive() => false; // only ever a child screen
		public override string ScreenName => Loc.T(_titleKey);

		// The list's one good is a choice, not an answer.
		public override bool EnterDoesOnlyOption => false;

		public override IEnumerable<ElementAction> GetActions() {
			yield return new ElementAction(ActionIds.Back, () => ParentScreen?.RemoveChild(this));
		}
	}

	/// <summary>
	/// The goods of one side of the trade, every one a number: how much of it is on the offer, out
	/// of all there is. Left and Right change it by one, with Ctrl by five and with Shift by ten;
	/// Enter types an amount (more than there is means all of it); Backspace is the game's Auto,
	/// the amount that evens out the two offers. Each change says the amount and then how the deal
	/// stands.
	///
	/// The amount goes straight to the panel, by the call its amount picker and its clicks make.
	/// </summary>
	internal sealed class TradeGoodsScreen: TraderPartScreen {
		private readonly bool _selling;

		public TradeGoodsScreen(TraderPanel panel, bool selling): base(panel, selling ? "economy.trade.sell" : "economy.trade.buy") {
			_selling = selling;
		}

		public override string Key => "economy.trade.goods";

		private TradingGoodsPanel Side => _selling ? Panel.villagePanel : Panel.traderPanel;

		public override void Build(GraphBuilder b) {
			int rows = 0;
			foreach (var good in Side.Offer.goods) {
				if (good.Value.Sum <= 0) continue;
				rows++;
				b.AddItem(ControlId.Structural("economy:trade:" + good.Key), Good(good.Key));
			}
			if (rows == 0) b.Line("economy:trade:none", () => Loc.T("economy.trade.none"));
		}

		// The panel makes its offers afresh after a trade, so a row finds its good each time.
		private TradingGood Find(string name) => Side.Offer.goods.TryGetValue(name, out var good) ? good : null;

		private NodeVtable Good(string name) {
			var model = MB.Settings.GetGood(name);
			Func<int> offered = () => Find(name)?.offeredAmount ?? 0;
			Func<int> all = () => Find(name)?.Sum ?? 0;
			var node = GraphNodes.Slider(() => model.displayName.Text,
				() => Loc.T("common.amount.of", new { amount = offered(), max = all() }),
				(sign, large) => {
					bool ctrl = Keyboard.current != null && Keyboard.current.ctrlKey.isPressed;
					if (!Offer(name, offered() + sign * (large ? 10 : ctrl ? 5 : 1))) ControlNodes.Refuse();
				});
			node.StateText = ControlNodes.Unrefused(() => Spoken.Join(offered().ToString(), TraderScreen.Balance(Panel)));
			node.OnSecondary = () => Offer(name, Side.autoSource(name));
			node.OnActivate = () => ScanPromptScreen.Open(model.displayName.Text, "", text => {
				if (int.TryParse(text.Trim(), out int amount) && Offer(name, amount)) Tts.Speak(TraderScreen.Balance(Panel));
			});
			// Enter only opens the prompt: the state line is for the changes.
			var state = node.StateText;
			node.StateText = () => ScreenManager.Current is ScanPromptScreen ? null : state();
			return node.With(GraphNodes.TooltipPart(() => Loc.T("economy.trade.each", new { price = Price(model).ToString("n2") })))
				.WithDetails(Details.Of(model));
		}

		// What one of the good is worth: the village's at the price the trader pays, the trader's at
		// the price the trader asks.
		private float Price(Eremite.Model.GoodModel model)
			=> _selling ? GameMB.TradeService.GetValueInCurrency(model) : GameMB.TradeService.GetBuyValueInCurrency(model);

		// False when the amount is what it was: the good is at its end.
		private bool Offer(string name, int amount) {
			var good = Find(name);
			if (good == null) return false;
			amount = Mathf.Clamp(amount, 0, good.Sum);
			if (amount == good.offeredAmount) return false;
			Side.SetNewOffer(good, amount);
			return true;
		}
	}

	/// <summary>The trader's perks, each bought with amber at once, by its own button.</summary>
	internal sealed class TradePerksScreen: TraderPartScreen {
		public TradePerksScreen(TraderPanel panel): base(panel, "economy.trader.perks") { }

		public override string Key => "economy.trade.perks";

		public override void Build(GraphBuilder b) {
			foreach (var slot in Panel.traderPanel.effectsSlots)
				if (GraphBuilderControls.Shown(slot)) Perk(b, slot);
		}

		// What a perk gives comes after its price, so the name is said without the amount on its
		// picture ("Chum Bucket: +1"). One with no amount keeps its kind: "Building Blueprint: Bakery".
		private static string Name(Eremite.Model.EffectModel model) => Amount(model) == null ? Spoken.Effect(model) : model.DisplayName;

		private static string Amount(Eremite.Model.EffectModel model) {
			string amount = TextUtil.StripRichText(model.GetAmountText());
			return string.IsNullOrWhiteSpace(amount) ? null : amount.Trim();
		}

		// The amount, unless the description says it.
		private static string Unsaid(Eremite.Model.EffectModel model) {
			string amount = Amount(model);
			return amount == null || (model.Description ?? "").Contains(amount.TrimStart('+', '-', '–')) ? null : amount;
		}

		// The game answers a price the village cannot pay with its failed sound only, so the reason
		// is said here.
		private static void Perk(GraphBuilder b, TradingRewardSlot slot) {
			var node = b.Button(slot.button, () => Name(slot.model))
				// The slot writes "15" and the picture of amber: put in words here, for in the whole
				// line the picture would be taken for part of what follows.
				.WithValue(() => slot.state.sold ? Loc.T("economy.trader.sold") : TextUtil.StripRichText(slot.price.text))
				.WithValue(() => !slot.state.sold && !slot.CanAfford() ? Loc.T("buildings.cost.lacking") : null, live: false)
				.WithValue(() => GraphBuilderControls.Shown(slot.discountText) ? Loc.T("economy.trader.discount", new { percent = slot.discountText.text.TrimStart('-', '–') }) : null)
				.WithValue(() => Unsaid(slot.model), live: false)
				.With(GraphNodes.TooltipPart(() => slot.model.Description))
				.WithThing(() => slot.model);
			var press = node.OnActivate;
			node.OnActivate = () => {
				bool refused = !slot.state.sold && !slot.CanAfford();
				press();
				if (refused) Tts.Speak(EconomyParts.NotEnough(MB.Settings.tradeCurrency.displayName.Text), interrupt: true);
			};
		}
	}
}
