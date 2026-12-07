using System.Collections.Generic;
using Eremite;
using Eremite.Model;
using Eremite.Model.State;
using Eremite.Model.Trade;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// A trader, from a <see cref="TraderModel"/> or a <see cref="TraderVisitState"/> (the visit
	/// that is on its way or in the settlement). What the encyclopedia's WikiTraderPreview shows
	/// (name, label, description) and, for a visit, what the trader panel shows: the time to
	/// arrival or to departure, the dialogue, the goods and perks on offer. The goods a trader
	/// buys and can bring come from the model, so a trader on the way can be planned for.
	/// </summary>
	public sealed class TraderRenderer: DetailsRenderer {
		private const string OnTheWay = "GameUI_TraderPanel_ProgressBar_Header";
		private const string OnTheWayStorm = "GameUI_TraderPanel_ProgressBar_Header_Storm";
		private const string TimerStorm = "GameUI_TraderPanel_ProgressBar_Timer_Storm";
		private const string TimeUntilDeparture = "GameUI_TraderPanel_TimeLeftTooltip_Desc";
		private const string TraderGoods = "GameUI_TraderPanel_TraderGoods";

		public override bool Handles(object thing) => thing is TraderModel || thing is TraderVisitState;

		private static TraderModel Model(object thing) {
			if (thing is TraderModel model) return model;
			var settings = GameData.Settings;
			return thing is TraderVisitState visit && settings != null && !string.IsNullOrEmpty(visit.trader)
				&& settings.ContainsTrader(visit.trader)
				? settings.GetTrader(visit.trader)
				: null;
		}

		public override string Name(object thing) {
			var model = Model(thing);
			return model != null ? model.displayName.Text : null;
		}

		public override void Render(object thing, DetailsDoc doc) {
			var model = Model(thing);
			if (model == null) return;
			// A visit is the settlement's own state: there is none to read outside one.
			var visit = GameData.InSettlement ? thing as TraderVisitState : null;
			bool arrived = visit != null && Arrived(visit);

			if (model.label != null) doc.Line(model.label.displayName.Text);
			doc.Text(Text(model.description));
			if (visit != null) WriteTimes(visit, arrived, doc);
			if (arrived) doc.Text(Text(model.dialogue));

			WriteGoods(doc, "tooltips.trader.buys", model.desiredGoods);
			if (arrived) {
				WriteOffer(visit, doc);
			} else {
				// What the trader may bring. The visit has its goods rolled already, but the game
				// shows them only once the trader is here.
				WriteGoods(doc, "tooltips.trader.always_sells", model.guaranteedOfferedGoods);
				WriteGoods(doc, "tooltips.trader.may_sell", model.offeredGoods);
			}
			WriteAssault(model, doc);
		}

		// The main trader is in the settlement between its arrival and its departure; a trader
		// brought by a building is there from the moment its visit exists.
		private static bool Arrived(TraderVisitState visit) =>
			visit.isExtra
			|| (ReferenceEquals(GameMB.TradeService.GetCurrentMainVisit(), visit)
				&& GameMB.TradeService.IsMainTraderInTheVillage());

		private static void WriteTimes(TraderVisitState visit, bool arrived, DetailsDoc doc) {
			var trade = GameMB.TradeService;
			if (arrived) {
				doc.Line(Loc.T("tooltips.trader.arrived"));
				// The panel has no departure timer for a trader brought by a building.
				if (!visit.isExtra)
					doc.Fact(GameData.Text(TimeUntilDeparture), GameData.MinSec(trade.GetStayingTimeLeft(visit)));
				return;
			}
			if (trade.IsTradingBlocked()) {
				doc.Text(trade.GetTradeBlockDesc());
				return;
			}
			string left = GameData.MinSec(trade.GetTimeLeftTo(visit));
			if (GameMB.CalendarService.Season == Season.Storm)
				doc.Fact(GameData.Text(OnTheWayStorm), GameData.Text(TimerStorm, left,
					GameData.MinSec(GameMB.CalendarService.GetTimeTillNextSeasonChange())));
			else
				doc.Fact(GameData.Text(OnTheWay), left);
		}

		// The trader's side of the panel: the goods left to buy, then the perks.
		private static void WriteOffer(TraderVisitState visit, DetailsDoc doc) {
			if (visit.goods != null) {
				bool headed = false;
				foreach (Good good in visit.goods) {
					if (good.IsNone() || good.amount <= 0) continue;
					if (!headed) doc.Heading(GameData.Text(TraderGoods));
					headed = true;
					doc.Link(good);
				}
			}
			if (visit.offeredEffects == null || visit.offeredEffects.Count == 0) return;
			doc.Heading(Loc.T("tooltips.trader.perks"));
			string currency = GameData.Settings.tradeCurrency.displayName.Text;
			foreach (var offered in visit.offeredEffects) {
				if (offered == null || string.IsNullOrEmpty(offered.effect)) continue;
				var effect = GameMB.GameModelService.GetEffect(offered.effect);
				if (effect == null) continue;
				string name = effect.DisplayName;
				string price = GameMB.TradeService.GetValueInCurrency(offered).RoundToInt().ToString();
				string line;
				if (offered.sold)
					line = Loc.T("tooltips.trader.perk_sold", new { name });
				else if (offered.discounted)
					// The discount as the slot writes it.
					line = Loc.T("tooltips.trader.perk_discounted", new { name, price, currency,
						discount = MB.TextsService.GetPercentage(0f - offered.priceRatio, showPlus: false, showMinus: true) });
				else
					line = Loc.T("tooltips.trader.perk", new { name, price, currency });
				doc.Line(line, effect);
			}
		}

		private static void WriteAssault(TraderModel model, DetailsDoc doc) {
			// Some traders can only be attacked once an effect allows it; outside a settlement
			// only the trader's own setting is known.
			bool can = GameData.InSettlement ? GameMB.EffectsService.CanAttackTrader(model) : model.canAssault;
			if (can) {
				doc.Line(Loc.T("tooltips.trader.can_assault"));
				return;
			}
			string reason = Text(model.assaultLockedTooltipText);
			if (string.IsNullOrWhiteSpace(TextUtil.StripRichText(reason))) doc.Line(Loc.T("tooltips.trader.cannot_assault"));
			else doc.Text(reason);
		}

		private static void WriteGoods(DetailsDoc doc, string labelKey, GoodModel[] goods) {
			if (goods == null) return;
			var names = new List<string>(goods.Length);
			var things = new List<object>(goods.Length);
			foreach (var good in goods) {
				if (good == null) continue;
				names.Add(good.displayName.Text);
				things.Add(good);
			}
			WriteList(doc, labelKey, names, things);
		}

		private static void WriteGoods(DetailsDoc doc, string labelKey, GoodRef[] goods) {
			if (goods == null) return;
			var names = new List<string>(goods.Length);
			var things = new List<object>(goods.Length);
			foreach (var good in goods) {
				if (good == null || good.good == null) continue;
				names.Add(Amount(good.amount, good.good));
				things.Add(good.good);
			}
			WriteList(doc, labelKey, names, things);
		}

		private static void WriteGoods(DetailsDoc doc, string labelKey, GoodRefWeight[] goods) {
			if (goods == null) return;
			var names = new List<string>(goods.Length);
			var things = new List<object>(goods.Length);
			foreach (var good in goods) {
				if (good == null || good.good == null) continue;
				names.Add(Amount(good.amount, good.good));
				things.Add(good.good);
			}
			WriteList(doc, labelKey, names, things);
		}

		private static string Amount(int amount, GoodModel good) =>
			Loc.T("tooltips.amount_of", new { amount, name = good.displayName.Text });

		// loc-used: tooltips.trader.buys, tooltips.trader.always_sells, tooltips.trader.may_sell
		private static void WriteList(DetailsDoc doc, string labelKey, List<string> names, List<object> things) {
			if (names.Count == 0) return;
			doc.Line(Loc.T(labelKey, new { goods = string.Join(", ", names) }), things.ToArray());
		}

		private static string Text(LocaText text) => text != null && text.HasText ? text.Text : null;
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	public static partial class DetailsDev {
		/// <summary>The trader with this model name, or the first whose model name or display
		/// name contains the text, ignoring case.</summary>
		public static TraderModel Trader(string name) {
			var traders = GameData.Settings.traders;
			foreach (var trader in traders)
				if (trader.Name == name) return trader;
			foreach (var trader in traders)
				if (trader.Name.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0
					|| trader.displayName.Text.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0)
					return trader;
			return null;
		}

		/// <summary>The settlement's main visit: the trader on the way or in the settlement.
		/// Null when no trader is coming.</summary>
		public static TraderVisitState CurrentVisit() => GameMB.TradeService.GetCurrentMainVisit();

		/// <summary>A visit of a trader brought by a building, from 0.</summary>
		public static TraderVisitState ExtraVisit(int index) {
			var visits = GameMB.StateService.Trade.extraVisits;
			return index >= 0 && index < visits.Count ? visits[index] : null;
		}
	}
}
#endif
