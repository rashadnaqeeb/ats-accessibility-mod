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
	/// The trader's window. With a trader in the village it is the game's own layout, one Tab stop
	/// per block: the trader (who it is, when it leaves, the assault button), the village's goods,
	/// the trader's goods, the trader's perks, and the deal (both totals, whether the trader
	/// accepts, Confirm). What is on offer from either side is the line on top of its goods, which
	/// Right opens into the goods offered.
	///
	/// A good is its slot in the panel. Enter is the slot's left click, which opens the game's
	/// amount picker (its own screen, <c>GoodSliderScreen</c>); Backspace is the slot's right
	/// click: everything onto the offer from a stock list, everything back from an offer list.
	/// The panel moves goods between its lists and reuses its slots by position, so a row is known
	/// by its good and finds the slot showing that good at the moment of the key.
	///
	/// Nothing is traded here: the totals are the panel's own texts, and the trade is the panel's
	/// Confirm button, which the game enables only while the trader accepts the offer.
	///
	/// With no trader in the village the window shows who comes next and when, and the button
	/// that pays to bring the trader at once.
	/// </summary>
	public sealed class TraderScreen: PopupScreen<TraderPanel> {
		public TraderScreen() : base(titleKey: "economy.trader.title") { }

		public override object InitialFocusStop => "content";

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
			b.Windows<Eremite.View.HUD.TraderPanelPopupButton>(panel);
			if (!Trading(panel)) {
				Waiting(b, panel);
				return;
			}

			b.BeginStop("content");
			b.Text(panel.labelText);
			b.Text(panel.dialogueText);
			if (GraphBuilderControls.Shown(panel.timeLeftText))
				b.Line("economy:trader:leaves", () => Loc.T("economy.trader.leaves", new { time = panel.timeLeftText.text }));
			b.Button(panel.assaultButton, () => ControlLabels.Of(panel.assaultButton) ?? Loc.T("economy.trader.assault"));

			Goods(b, panel.villagePanel, village: true, "economy.trade.village.stock", "economy.trade.village.offer");
			Goods(b, panel.traderPanel, village: false, "economy.trade.trader.stock", "economy.trade.trader.offer");
			Perks(b, panel.traderPanel);

			b.BeginStop("deal");
			b.Line("economy:trade:balance", () => Balance(panel));
			b.Add(panel.confirmButton, () => Confirm(panel));
			b.Move(panel.moveButton);
		}

		// ---- the goods lists ----

		private static void Goods(GraphBuilder b, TradingGoodsPanel panel, bool village, string titleKey, string offerKey) {
			string prefix = "economy:trade:" + (village ? "village:" : "trader:");
			b.BeginStop(prefix).PushContext(Loc.T(titleKey), Loc.T("common.role.list"));
			Offer(b, panel, village, prefix + "offer:", Loc.T(offerKey));
			if (Rows(b, panel, panel.storageSlots, village, offered: false, prefix + "stock:") == 0)
				b.Line(prefix + "none", () => Loc.T("economy.trade.none")).LandGroup = prefix + "stock:";
			b.PopContext();
		}

		// "Your Offer, 10 Meat, 5 Planks, 3.50 Amber". The panel's one total is the value of what is
		// on the offer; Space reads the game's tooltip on it (the goods' worth and the trader's margin).
		private static void Offer(GraphBuilder b, TradingGoodsPanel panel, bool village, string prefix, string name) {
			var goods = new List<string>();
			foreach (var slot in panel.offerSlots)
				if (GraphBuilderControls.Shown(slot)) goods.Add(Spoken.Good(slot.good));
			var id = ControlId.Structural(prefix + "total");
			var head = (goods.Count == 0 ? GraphNodes.Text(() => name) : GraphNodes.Group(() => name))
				.WithValue(() => goods.Count == 0 ? Loc.T("economy.trade.none") : Spoken.Join(Spoken.Join(goods), panel.priceText.text), live: false)
				.WithControlDetails(panel.priceTextTrigger).NoDescription();
			head.LandGroup = prefix;
			if (goods.Count == 0) {
				b.AddItem(id, head);
				return;
			}
			b.BeginGroup(id, head);
			if (b.IsExpanded(id)) Rows(b, panel, panel.offerSlots, village, offered: true, prefix);
			b.EndGroup();
		}

		// A row that leaves its list hands the focus to a neighbour in the same list (LandGroup),
		// never to another list or the assault button.
		private static int Rows(GraphBuilder b, TradingGoodsPanel panel, List<TradingGoodSlot> slots, bool village, bool offered, string prefix) {
			int rows = 0;
			foreach (var slot in slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				rows++;
				string good = slot.GoodName;
				var node = Good(panel, slots, good, village, offered);
				node.LandGroup = prefix;
				b.AddItem(ControlId.Structural(prefix + good), node);
			}
			return rows;
		}

		private static TradingGoodSlot Find(List<TradingGoodSlot> slots, string good) {
			foreach (var slot in slots)
				if (GraphBuilderControls.Shown(slot) && slot.GoodName == good) return slot;
			return null;
		}

		private static NodeVtable Good(TradingGoodsPanel panel, List<TradingGoodSlot> slots, string good, bool village, bool offered) {
			var model = MB.Settings.GetGood(good);
			Func<string> name = () => model.displayName.Text;
			Func<TradingGoodSlot> slot = () => Find(slots, good);
			var node = GraphNodes.Button(name,
				() => {
					var live = slot();
					if (live == null || !Press.Left(live.multiButton)) ControlNodes.Refuse();
				},
				() => {
					var live = slot();
					return live == null || Press.Usable(live.multiButton);
				}, pressWhenDisabled: true);
			node.OnSecondary = () => {
				var live = slot();
				int amount = live != null ? live.good.amount : 0;
				if (live == null || !Press.Right(live.multiButton)) {
					ControlNodes.Refuse();
					return;
				}
				// The row leaves this list, so the key's result is said here: what came off the
				// offer, or how much of the good is on it now.
				string result = offered ? Loc.T("economy.trade.removed", new { name = name(), amount })
					: Loc.T(village ? "economy.trade.offered_all" : "economy.trade.taken_all", new { name = name(), amount = panel.Offer.goods[good].offeredAmount });
				Tts.Speak(result, interrupt: true);
			};
			node.WithValue(() => slot()?.good.amount.ToString())
				.With(GraphNodes.TooltipPart(() => UnitPrice(slot(), model)))
				.WithDetails(Details.Of(model));
			return node;
		}

		// What one of the good is worth, as the slot's own tooltip shows it: the village's goods at
		// the price the trader pays, the trader's at the price the trader asks.
		private static string UnitPrice(TradingGoodSlot slot, Eremite.Model.GoodModel model) {
			if (slot == null) return null;
			bool buying = (slot.goodSlot.tooltipMode & GoodTooltipMode.BuyValue) != 0;
			float price = buying ? GameMB.TradeService.GetBuyValueInCurrency(model) : GameMB.TradeService.GetValueInCurrency(model);
			return Loc.T("economy.trade.each", new { price = price.ToString("n2") });
		}

		// ---- the trader's perks ----

		private static void Perks(GraphBuilder b, TradingGoodsPanel panel) {
			bool any = false;
			foreach (var slot in panel.effectsSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				if (!any) {
					any = true;
					b.BeginStop("perks").PushContext(Loc.T("economy.trader.perks"), Loc.T("common.role.list"));
				}
				Perk(b, slot);
			}
			if (any) b.PopContext();
		}

		// A perk is bought with amber at once, by its own button. The game answers a price the
		// village cannot pay with its failed sound only, so the reason is said here.
		private static void Perk(GraphBuilder b, TradingRewardSlot slot) {
			var node = b.Button(slot.button, () => Spoken.Effect(slot.model))
				.WithValue(() => slot.state.sold ? Loc.T("economy.trader.sold") : slot.price.text)
				.WithValue(() => !slot.state.sold && !slot.CanAfford() ? EconomyParts.NotEnough(MB.Settings.tradeCurrency.displayName.Text) : null, live: false)
				.WithValue(() => GraphBuilderControls.Shown(slot.discountText) ? Loc.T("economy.trader.discount", new { percent = slot.discountText.text.TrimStart('-', '–') }) : null)
				.With(GraphNodes.TooltipPart(() => slot.model.Description))
				.WithThing(() => slot.model);
			var press = node.OnActivate;
			node.OnActivate = () => {
				bool refused = !slot.state.sold && !slot.CanAfford();
				press();
				if (refused) Tts.Speak(EconomyParts.NotEnough(MB.Settings.tradeCurrency.displayName.Text), interrupt: true);
			};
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
