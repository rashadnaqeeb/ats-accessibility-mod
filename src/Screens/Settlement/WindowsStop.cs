using System;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings;
using Eremite.Buildings.View;
using Eremite.Model;
using Eremite.Model.State;
using Eremite.View;
using Eremite.View.HUD;
using Eremite.View.HUD.Monitors;
using Eremite.View.HUD.Reputation;
using Eremite.View.Popups.Recipes;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// The HUD's last stop: the game's row of buttons that open its windows (ControlHUD), in the
	/// game's order, each present while the game shows it: orders, recipes, trade routes,
	/// consumption, payments, trends. The game menu is Escape on the map. Enter clicks the button. A button the game
	/// has greyed out says "disabled", and Space reads its tooltip, which says why.
	///
	/// After them, when the next blueprints, cornerstones, newcomers, trader and altar charge come. Each
	/// moves to the "waiting" stop once it is there. A trader or an altar pick whose marker the player
	/// has dismissed there comes back here, where Enter opens it as the marker did.
	///
	/// Under the buttons is the HUD's "Read more" list, when the game shows one: encyclopedia
	/// topics it suggests. Enter opens the topic, Backspace dismisses it.
	/// </summary>
	internal static class WindowsStop {
		public const string Key = "windows";

		public static void Build(GraphBuilder b) {
			b.PushContext(Loc.T("settlement.windows.name"));
			var row = HudViews.Get<ControlHUD>();
			if (row != null && GraphBuilderControls.Shown(row))
				foreach (SimpleLayoutsElement element in row.buttons)
					if (GraphBuilderControls.Shown(element)) Window(b, element);
			Coming(b);
			b.PopContext();

			var topics = HudViews.Get<TopicsHUD>();
			if (topics != null && GraphBuilderControls.Shown(topics)) {
				bool open = false;
				foreach (TopicsHUDSlot slot in topics.slots) {
					if (!GraphBuilderControls.Shown(slot) || slot.topic == null) continue;
					if (!open) {
						b.PushContext(HeaderOf(topics) ?? Loc.T("settlement.windows.topics"), Loc.T("common.role.list"));
						open = true;
					}
					b.AddItem(HudViews.Shown("settlement:windows:topic", slot.topic), ControlNodes.Button(slot.button, () => slot.contentText.text));
				}
				if (open) b.PopContext();
			}
		}

		// What the player will next have to see to, and when. Once it is there, it is a button in the
		// "waiting" stop and not here. The clocks tick every second: read when asked for, never live.
		private static void Coming(GraphBuilder b) {
			var blueprints = HudViews.Get<ReputationRewardButton>();
			if (blueprints == null || !blueprints.content.activeInHierarchy) {
				int at = (int)GameMB.ReputationService.Reputation.Value + 1, win = GameMB.ReputationService.GetReputationToWin();
				while (at < win && !GameMB.ReputationRewardsService.HasRewardFor(at)) at++;
				if (at < win) b.Line("settlement:coming:blueprints", () => Loc.T("settlement.coming.blueprints", new { reputation = at }));
			}

			var cornerstones = HudViews.Control<SeasonRewardsButton>();
			if (cornerstones == null || !GraphBuilderControls.Shown(cornerstones)) {
				var next = StatusStop.NextCornerstones();
				if (next != null)
					b.Line("settlement:coming:cornerstones", () => Loc.T("settlement.coming.cornerstones", new {
						time = StatusStop.Duration(GameMB.CalendarService.GetSecondsLeftTo(next.Date)), season = next.season.Localize(), year = next.year }));
			}

			// The game keeps its button on the HUD between visits, greyed out. The line is that
			// button's, so its tooltip, the same wait, shows for an onlooker.
			var newcomers = HudViews.Control<NewcomersPopupButton>();
			if (newcomers != null && GraphBuilderControls.Shown(newcomers) && !GameMB.NewcomersService.AreNewcomersWaitning())
				b.Line(newcomers.button, () => Loc.T("settlement.coming.newcomers", new { time = StatusStop.Duration(GameMB.NewcomersService.GetTimeToNextVisit()) }));

			// The game shows who is on the way at a trading post.
			var trade = GameMB.TradeService;
			var visit = trade.GetCurrentMainVisit();
			if (visit != null && trade.HasAnyTradePost() && !trade.IsMainTraderInTheVillage())
				b.AddItem(ControlId.Structural("settlement:coming:trader"), GraphNodes.Button(() => trade.IsTradingBlocked()
						? Spoken.Join(Loc.T("settlement.coming.trader"), trade.GetTradeBlockDesc())
						: Loc.T("settlement.coming.trader_in", new { name = Details.NameOf(visit), time = StatusStop.Duration(trade.GetTimeLeftTo(visit)
							// On the road only once the storm is over.
							+ (GameMB.CalendarService.Season == Season.Storm ? GameMB.CalendarService.GetTimeTillNextSeasonChange() : 0f)) }),
						// The game's own way here is the button for it on top of its other windows.
						() => {
							if (trade.IsTradingBlocked()) Tts.Speak(trade.GetTradeBlockDesc(), interrupt: true);
							else Eremite.Buildings.UI.Trade.TraderPanel.Instance.Show(trade.GetCurrentMainVisit(), playShowAnim: true);
						})
					.WithThing(() => visit));

			if (visit != null && trade.HasAnyTradePost() && trade.IsMainTraderInTheVillage()) Dismissed(b, visit);
			foreach (var extra in GameMB.StateService.Trade.extraVisits) Dismissed(b, extra);

			var altar = HudViews.Get<AltarIndicator>();
			if (altar != null && !altar.IsShown() && GameMB.AltarService.HasActivePick())
				b.AddItem(ControlId.Structural("settlement:dismissed:altar"), GraphNodes.Button(() => Loc.T("settlement.waiting.altar", new {
					altar = GameData.Text("Building_Altar_Name"), time = StatusStop.Duration(GameMB.CalendarService.GetTimeTillNextSeasonChange()) }),
					() => {
						MB.SoundsManager.PlayButtonSound(); // the marker's click (MultiButtonSound)
						altar.OnLeftClicked();
					}));

			if (GameMB.EffectsService.IsAltarActive() && !GameMB.AltarService.HasActivePick()) {
				int charge = StatusStop.NextAltarCharge();
				if (charge > 0)
					b.Line("settlement:coming:altar", () => Loc.T("settlement.coming.altar", new { altar = GameData.Text("Building_Altar_Name"), reputation = charge }));
			}
		}

		// A trader in the village whose marker was dismissed. Enter picks the building the trader is
		// at, as the marker's click does (TraderIndicator.OnLeftClicked).
		private static void Dismissed(GraphBuilder b, TraderVisitState visit) {
			if (!visit.indicatorDismissed) return;
			b.AddItem(ControlId.Structural("settlement:dismissed:trader:" + visit.trader + visit.sourceId),
				GraphNodes.Button(() => Loc.T("settlement.waiting.trader", new { name = Details.NameOf(visit) }), () => {
					Building at = null;
					if (visit.isExtra) at = GameMB.BuildingsService.GetBuilding(visit.sourceId);
					else
						foreach (var post in GameMB.BuildingsService.TradingPosts.Values)
							if (at == null && post.IsFinished()) at = post;
					// The handler's own test: in the game's demolish mode a pick destroys the building.
					MB.SoundsManager.PlayButtonSound(); // the marker's click (MultiButtonSound)
					if (at != null && !GameMB.ModeService.BuildingDestructionMode.Value) GameMB.GameInputService.Pick(at);
				}).WithThing(() => visit));
		}

		// The list's own title ("Read More:").
		private static string HeaderOf(TopicsHUD topics) {
			var text = topics.header != null ? topics.header.GetComponentInChildren<TMP_Text>() : null;
			return text != null && !string.IsNullOrWhiteSpace(text.text) ? TextUtil.WithoutColon(text.text.Trim()) : null;
		}

		// One button of the row. Each is a small view class of its own that holds the Button; the
		// buttons are pictures, so each gets its name here.
		// The mod's key that opens the window from the map (HudShortcuts), said with its button. The
		// game's own key is left out of the button's tooltip while the mod holds the keyboard.
		private static NodeAnnouncement Shortcut(string name)
			=> new NodeAnnouncement(() => Input.InputManager.KeyOf("settlement.go." + name));

		private static void Window(GraphBuilder b, SimpleLayoutsElement element) {
			if (element.TryGetComponent(out OrdersPopupButton orders))
				b.Button(orders.button, () => Loc.T("settlement.windows.orders")).With(Shortcut("orders"))
					.WithRefusal(() => Refusal(orders));
			else if (element.TryGetComponent(out RecipesPopupButton recipes))
				b.Button(recipes.button, () => Loc.T("settlement.windows.recipes")).With(Shortcut("recipes"));
			else if (element.TryGetComponent(out TradeRoutesPopupButton routes))
				b.Button(routes.button, () => Loc.T("settlement.windows.routes")).With(Shortcut("routes"))
					// The two counters on the button: routes to collect and routes that can start.
					.With(Counter(routes.toCollectCounter, "settlement.windows.routes.collect"))
					.With(Counter(routes.toStartCounter, "settlement.windows.routes.start"))
					.WithRefusal(() => Refusal(routes));
			else if (element.TryGetComponent(out ConsumptionPopupButton consumption))
				b.Button(consumption.button, () => Loc.T("settlement.windows.consumption"))
					.With(Shortcut("consumption"))
					.WithRefusal(() => Refusal(consumption));
			else if (element.TryGetComponent(out PaymentsPopupButton payments))
				b.Button(payments.button, () => Loc.T("settlement.windows.payments")).With(Shortcut("payments"))
					.WithValue(() => GameMB.StateService.Effects.payments.Count.ToString(), live: false);
			else if (element.TryGetComponent(out TrendsPopupButton trends))
				b.Button(trends.button, () => Loc.T("settlement.windows.trends")).With(Shortcut("trends"));
			else if (element.TryGetComponent(out GameMenuButton _))
				return; // Escape on the map
			else if (element.TryGetComponent(out SeasonRewardsButton _) || element.TryGetComponent(out NewcomersPopupButton _))
				return; // in the "waiting" stop
			else {
				// A button this mod does not know: offered under the name its tooltip gives it.
				var button = element.GetComponentInChildren<UnityEngine.UI.Button>();
				if (button == null) return;
				string name = Details.NameOfControl(button);
				if (!string.IsNullOrWhiteSpace(name)) b.Button(button, () => Details.NameOfControl(button));
			}
		}

		// Why the game holds a window's button greyed, in its tooltip's words; null while it does
		// not (another refusal, a tutorial lock, then says its own). The map's keys for the same
		// windows say the same (HudShortcuts).
		internal static string Refusal(OrdersPopupButton orders)
			=> GameMB.OrdersService.AreOrdersLocked() ? orders.GetTooltipDesc() : null;

		internal static string Refusal(TradeRoutesPopupButton routes)
			=> routes.ShouldBeInteractable() ? null : routes.GetTooltipDesc();

		internal static string Refusal(ConsumptionPopupButton consumption)
			=> consumption.IsUnlocked() ? null : consumption.GetTooltipDesc();

		// loc-used: settlement.windows.routes.collect, settlement.windows.routes.start
		private static NodeAnnouncement Counter(TMP_Text counter, string textKey)
			=> new NodeAnnouncement(() => counter != null && GraphBuilderControls.Shown(counter)
				? Loc.T(textKey, new { count = counter.text }) : null);
	}
}
