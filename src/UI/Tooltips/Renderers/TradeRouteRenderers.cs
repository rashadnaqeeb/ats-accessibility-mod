using System.Collections.Generic;
using Eremite;
using Eremite.Model;
using Eremite.Model.State;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>The game's texts of the trade routes popup that both renderers use.</summary>
	internal static class TradeRouteTexts {
		public const string GoodsLabel = "GameUI_TradeRoutesPopup_GoodsLabel";
		public const string Payment = "GameUI_TradeRoutesPopup_Payment";
		public const string FuelLabel = "GameUI_TradeRoutesPopup_FuelLabel";
		public const string TravelTimeLabel = "GameUI_TradeRoutesPopup_TravelTimeLabel";
		public const string Progress = "GameUI_TradeRoutesPopup_TownTooltip_Progress";

		/// <summary>A town's name as the game's slots write it: some are text keys, the rest
		/// (other players' towns) are the name itself.</summary>
		public static string TownName(string name, bool isStatic) =>
			isStatic && !string.IsNullOrEmpty(name) ? GameData.Text(name) : name;

		/// <summary>The reason the game gives when an effect has stopped the trade routes.
		/// Nothing while they run.</summary>
		public static void WriteBlocked(DetailsDoc doc) {
			var routes = GameMB.TradeRoutesService;
			if (routes.AreTradeRoutesBlocked()) doc.Text(EffectFacts.Try(routes.GetTradeRoutesBlockDesc));
		}
	}

	/// <summary>
	/// A town of the trade routes popup, from a <see cref="TradeTownState"/>. What the game's
	/// TradeTownSlotTooltip shows (name, type, standing, progress to the next standing level,
	/// faction, distance), then what the popup shows for the town: its offers as TownOfferSlot
	/// writes them (goods wanted, payment, travel cost, travel time, and why one cannot be
	/// started) and the price of one more offer, from the town slot's ExtendOffersSlot.
	/// </summary>
	public sealed class TradeTownRenderer: DetailsRenderer<TradeTownState> {
		private const string Type = "GameUI_TradeRoutesPopup_TownTooltip_Type";
		private const string Standing = "GameUI_TradeRoutesPopup_TownTooltip_Standing";
		private const string LevelText = "GameUI_TradeRoutesPopup_TownTooltip_Level_Text";
		private const string ProgressMax = "GameUI_TradeRoutesPopup_TownTooltip_Progress_Max";
		private const string ProgressText = "GameUI_TradeRoutesPopup_TownTooltip_Progress_Text";
		private const string Faction = "GameUI_TradeRoutesPopup_TownTooltip_Faction";
		private const string Distance = "GameUI_TradeRoutesPopup_TownTooltip_Distance";
		private const string Offers = "GameUI_TradeRoutesPopup_RoutesHeader";
		private const string Accepted = "GameUI_TradeRoutesPopup_InProgress";
		private const string CannotStart = "GameUI_TradeRoutesPopup_AcceptButtonTooltip_Desc";
		private const string LimitReached = "GameUI_TradeRoutesPopup_AcceptButtonTooltip_Full";
		private const string NoGoods = "GameUI_TradeRoutesPopup_AcceptButtonTooltip_NoGoods";
		private const string NoProvisions = "GameUI_TradeRoutesPopup_AcceptButtonTooltip_NoProvisions";
		private const string ExtendOffers = "GameUI_TradeRoutesPopup_ExtendOffers";
		private const string ExtendOffersDesc = "GameUI_TradeRoutesPopup_ExtendOffers_Desc";
		private const string ExtendOffersMax = "GameUI_TradeRoutesPopup_ExtendOffers_Max";

		protected override string Name(TradeTownState town) => TradeRouteTexts.TownName(town.townName, town.hasStaticName);

		protected override void Render(TradeTownState town, DetailsDoc doc) {
			var settings = GameData.Settings;
			// A town is the settlement's own state: its standing and offers are asked of the
			// settlement's services.
			if (settings == null || !GameData.InSettlement) return;
			var routes = GameMB.TradeRoutesService;

			if (!string.IsNullOrEmpty(town.biome) && settings.ContainsBiome(town.biome))
				doc.Fact(SpeciesText.Label(Type), SpeciesText.Of(settings.GetBiome(town.biome).townName));
			doc.Fact(SpeciesText.Label(Standing),
				GameData.Text(LevelText, EffectFacts.Try(() => routes.GetStandingLabelFor(town)), town.standingLevel));
			doc.Fact(SpeciesText.Label(TradeRouteTexts.Progress), town.isMaxStanding
				? GameData.Text(ProgressMax)
				: GameData.Text(ProgressText, town.currentStandingValue, town.valueForLevelUp, settings.tradeCurrency.GetNameWithIcon()));
			// The tooltip writes a dash for a town of no faction: the line is left out.
			if (!string.IsNullOrEmpty(town.faction) && settings.ContainsFaction(town.faction))
				doc.Fact(SpeciesText.Label(Faction), settings.GetFaction(town.faction).displayName.Text);
			doc.Fact(SpeciesText.Label(Distance), town.distance.ToString());

			TradeRouteTexts.WriteBlocked(doc);
			WriteOffers(town, doc);
			doc.EndSection();
			doc.Fact(GameData.Text(ExtendOffers), routes.ReachedMaxOffers(town)
				? GameData.Text(ExtendOffersMax)
				: GameData.Text(ExtendOffersDesc, routes.GetOfferExtendingPrice(town).ToIconNameString(settings)));
		}

		// One line an offer, in the popup's order of columns. The amounts are those of the
		// number of loads the offer is set to, as its slots show them.
		private static void WriteOffers(TradeTownState town, DetailsDoc doc) {
			if (town.offers == null || town.offers.Count == 0) return;
			var routes = GameMB.TradeRoutesService;
			doc.Heading(GameData.Text(Offers));
			foreach (TownOfferState offer in town.offers) {
				if (offer == null) continue;
				Good good = routes.GetFullGood(offer);
				// A started offer keeps its place in the list and shows only that it was taken.
				if (offer.accpeted) {
					doc.Fact(Details.NameOf(good), GameData.Text(Accepted), good);
					continue;
				}
				Good price = routes.GetFullPrice(offer);
				Good fuel = routes.GetFullFuel(offer);
				string line = Loc.T("tooltips.tradetown.offer", new {
					good = Details.NameOf(good),
					price = Details.NameOf(price),
					cost_label = GameData.Text(TradeRouteTexts.FuelLabel),
					cost = Details.NameOf(fuel),
					time_label = GameData.Text(TradeRouteTexts.TravelTimeLabel),
					time = GameData.MinSec(GameMB.EffectsService.GetTradeRoutesTravelTime(routes.GetFullTravelTime(offer))) });
				string blocked = Blocked(offer);
				if (blocked != null) line = Loc.T("tooltips.tradetown.offer_blocked", new { offer = line, reason = blocked });
				doc.Line(line, good, price, fuel);
			}
		}

		// "Can't start trade route: limit reached, not enough goods.", as the offer's button says
		// it while it is disabled. Null for an offer that can be started.
		private static string Blocked(TownOfferState offer) {
			var routes = GameMB.TradeRoutesService;
			if (routes.CanAccept(offer)) return null;
			var reasons = new List<string>();
			if (routes.HasReachedLimit()) reasons.Add(GameData.Text(LimitReached));
			if (!routes.HaveEnoughGoodsFor(offer)) reasons.Add(GameData.Text(NoGoods));
			if (!routes.HaveEnoughFuelFor(offer)) reasons.Add(GameData.Text(NoProvisions));
			return reasons.Count == 0 ? null : GameData.Text(CannotStart, string.Join(", ", reasons));
		}
	}

	/// <summary>
	/// A trade route under way, from a <see cref="RouteState"/>. What the game's
	/// ActiveRouteSlotTooltip shows (the town, the goods sent, the travel cost paid, the payment)
	/// and what the ActiveRouteSlot shows: the time left with its bar, or that the payment waits
	/// to be collected.
	/// </summary>
	public sealed class RouteRenderer: DetailsRenderer<RouteState> {
		// The game's own "Time left: 02:30".
		private const string TimeLeft = "Effect_RemovalStatePreview_Generic_TimeLeft";

		private static string TownName(RouteState route) => TradeRouteTexts.TownName(route.townName, route.hasStaticName);

		protected override string Name(RouteState route) =>
			Loc.T("tooltips.route.name", new { good = Details.NameOf(route.good), town = TownName(route) });

		protected override void Render(RouteState route, DetailsDoc doc) {
			if (!GameData.InSettlement) return;
			var town = Town(route);
			if (town != null) doc.Link(town);
			else doc.Line(TownName(route));
			doc.Fact(GameData.Text(TradeRouteTexts.GoodsLabel), Details.NameOf(route.good), route.good);
			doc.Fact(GameData.Text(TradeRouteTexts.Payment), Details.NameOf(route.price), route.price);
			doc.Fact(GameData.Text(TradeRouteTexts.FuelLabel), Details.NameOf(route.fuel), route.fuel);

			var routes = GameMB.StateService.Trade.routes;
			// Collected while its page was open: there is no more to say about it.
			if (routes == null || !routes.Contains(route)) return;
			if (GameMB.TradeRoutesService.CanCollect(route)) {
				doc.Line(Loc.T("tooltips.route.ready"));
				return;
			}
			TradeRouteTexts.WriteBlocked(doc);
			doc.Fact(SpeciesText.Label(TradeRouteTexts.Progress), MB.TextsService.GetPercentage(route.progress.RoundToPerc()));
			doc.Line(GameData.Text(TimeLeft, GameData.MinSec(
				GameMB.EffectsService.GetTradeRoutesTravelTime(route.travelTime) * (1f - route.progress))));
		}

		// The town the route goes to, which the route names only by its id.
		private static TradeTownState Town(RouteState route) {
			var towns = GameMB.StateService.Trade.tradeTowns;
			if (towns == null) return null;
			foreach (var town in towns)
				if (town != null && town.id == route.townId) return town;
			return null;
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	using Eremite;
	using Eremite.Model.State;

	public static partial class DetailsDev {
		/// <summary>A town of the settlement's trade routes, from 0. Null past the last, or
		/// where the settlement has none.</summary>
		public static TradeTownState TradeTown(int index) {
			var towns = GameMB.StateService.Trade.tradeTowns;
			return towns != null && index >= 0 && index < towns.Count ? towns[index] : null;
		}

		/// <summary>A trade route under way or waiting to be collected, from 0.</summary>
		public static RouteState Route(int index) {
			var routes = GameMB.StateService.Trade.routes;
			return routes != null && index >= 0 && index < routes.Count ? routes[index] : null;
		}
	}
}
#endif
