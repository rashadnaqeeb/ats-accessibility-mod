using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings.UI.Trade;
using Eremite.View.HUD;
using UnityEngine;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// The trader's window. With a trader in the village it is one list: who it is and when it
	/// leaves; Sell, Buy and Perks, each opening a list of its own (<see cref="TradeGoodsScreen"/>,
	/// <see cref="TradePerksScreen"/>), with what is on offer from that side; how the deal stands,
	/// Trade, the assault button and moving the building.
	///
	/// Nothing is traded by the mod: the totals are the panel's own texts, and the trade is the
	/// panel's Trade button, which the game enables only while the trader accepts the offer.
	///
	/// With no trader in the village the window shows who comes next and when, and the button
	/// that pays to bring the trader at once.
	/// </summary>
	public sealed class TraderScreen: PopupScreen<TraderPanel> {
		public TraderScreen() : base(titleKey: "economy.trader.title") { }

		public override IEnumerable<object> LookThings {
			get {
				if (View == null) yield break;
				if (Trading(View)) yield return View.visit;
				else yield return View;
			}
		}

		private static bool Trading(TraderPanel panel) => panel.tradeContent.activeInHierarchy;

		protected override string Title(TraderPanel panel)
			=> Trading(panel) && !string.IsNullOrWhiteSpace(panel.nameText.text) ? panel.nameText.text : base.Title(panel);

		// The panel's Cancel (it also plays the trader's parting sound) where the game shows one,
		// else the cross the game itself presses on Escape.
		protected override Component CloseControl(TraderPanel panel) {
			var cancel = Trading(panel) ? panel.cancelButton : panel.emptyCancelButton;
			return GraphBuilderControls.Shown(cancel) ? cancel : base.CloseControl(panel);
		}

		protected override void Build(GraphBuilder b, TraderPanel panel) {
			if (!Trading(panel)) {
				Waiting(b, panel);
				return;
			}

			b.BeginStop("content");
			b.Text(panel.labelText);
			b.Text(panel.dialogueText);
			if (GraphBuilderControls.Shown(panel.timeLeftText))
				b.Line("economy:trader:leaves", () => Loc.T("economy.trader.leaves", new { time = panel.timeLeftText.text }));
			Offers(b, panel, panel.villagePanel, "economy.trade.sell", () => new TradeGoodsScreen(panel, selling: true));
			Offers(b, panel, panel.traderPanel, "economy.trade.buy", () => new TradeGoodsScreen(panel, selling: false));
			if (panel.traderPanel.effectsSlots.Exists(GraphBuilderControls.Shown))
				b.AddItem(ControlId.Structural("economy:trade:perks"),
					GraphNodes.Button(() => Loc.T("economy.trader.perks"), () => ScreenManager.Current?.PushChild(new TradePerksScreen(panel))));
			b.Line("economy:trade:balance", () => Balance(panel));
			b.Add(panel.confirmButton, () => Confirm(panel));
			// A trader that cannot be attacked: the game's tooltip on the greyed button says why.
			b.Button(panel.assaultButton, () => ControlLabels.Of(panel.assaultButton) ?? Loc.T("economy.trader.assault"))
				.WithRefusal(() => panel.CanAssaultTrader() ? null : panel.GetAssaultTooltipDesc());
			b.Move(panel.moveButton);
		}

		// "Sell, 10 Meat, 5 Planks". Space reads the game's tooltip on that side's total (the goods'
		// worth and the trader's margin).
		private static void Offers(GraphBuilder b, TraderPanel panel, TradingGoodsPanel side, string labelKey, Func<Screen> part) {
			b.AddItem(ControlId.Structural(labelKey), GraphNodes.Button(() => Loc.T(labelKey), () => ScreenManager.Current?.PushChild(part()))
				.WithValue(() => {
					var goods = new List<string>();
					foreach (var good in side.Offer.goods.Values)
						if (good.offeredAmount > 0) goods.Add(Spoken.Good(good.ToOffered()));
					return Spoken.Join(goods);
				}, live: false)
				.WithControlDetails(side.priceTextTrigger).NoDescription());
		}

		// ---- the deal ----

		internal static string Balance(TraderPanel panel) {
			string state;
			if (panel.traderBar.currentRatio < 0f) state = Loc.T("economy.trade.too_low");
			else if (!panel.traderBar.IsAccepted()) state = Loc.T("economy.trade.nothing_taken");
			else state = Loc.T("economy.trade.accepted");
			return Loc.T("economy.trade.balance", new {
				offer = panel.villagePanel.priceText.text, asked = panel.traderPanel.priceText.text, state });
		}

		// The game enables Confirm only while the trader accepts. A press it refuses says why, and
		// a trade that went through says so: the panel itself only plays a sound and clears both offers.
		private static NodeVtable Confirm(TraderPanel panel) {
			return ControlNodes.Button(panel.confirmButton)
				.WithResult(() => Loc.T("economy.trade.done"))
				.WithRefusal(() => Loc.T(panel.traderBar.currentRatio < 0f ? "economy.trade.too_low" : "economy.trade.nothing_taken"));
		}

		// ---- no trader in the village ----

		private void Waiting(GraphBuilder b, TraderPanel panel) {
			var waiting = panel.noTraderPanel;
			b.BeginStop("content");
			b.Text(waiting.nameText);
			b.Text(waiting.descText);
			// In a storm the game's header says that the trader waits it out, and the time has the
			// storm's beside it.
			Func<string> arrives = () => waiting.timeHeaderText.text == GameData.Text("GameUI_TraderPanel_ProgressBar_Header")
				? Loc.T("economy.trader.arrives", new { time = waiting.timeText.text })
				: waiting.timeHeaderText.text + ", " + waiting.timeText.text;
			if (GraphBuilderControls.Shown(waiting.timeText)) b.Line("economy:trader:arrives", arrives);
			// Calling the trader costs Impatience (the game's tooltip says so; the button shows only
			// the number). A refused press says the tooltip's reason; a press that went through,
			// the new time of arrival.
			b.Button(waiting.forceButton, () => ControlLabels.Of(waiting.forceButton) ?? Loc.T("economy.trader.force"))
				.WithValue(() => Loc.T("economy.trader.force_price", new { price = waiting.forcePriceText.text }))
				.WithResult(arrives)
				.WithRefusal(() => GameData.Text(waiting.GetForceButtonTooltipTextKey()));
			b.Text(waiting.noTraderText);
			b.Move(panel.moveButton);
		}
	}
}
