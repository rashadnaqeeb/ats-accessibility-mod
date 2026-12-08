using System;
using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.Events.Core;
using Eremite;
using Eremite.Buildings;
using Eremite.Characters.Villagers;
using Eremite.Model;
using Eremite.Model.Orders;
using Eremite.Model.State;
using Eremite.Services;
using UniRx;
using UnityEngine;

namespace ATSAccessibility.Events {
	/// <summary>
	/// The settlement's events. Each registration names the event, its settings group and its
	/// switch, then hooks the game and says what happened. The game's own wording is used wherever
	/// it has one: the texts of its alerts, its names for seasons, glades, buildings and goods.
	///
	/// What is not here on purpose:
	/// <list type="bullet">
	/// <item>Game won or lost: the result popup opens by itself and its screen says it.</item>
	/// <item>The blueprint and cornerstone popups opening: their screens say it. The events here
	/// say that a pick has become available.</item>
	/// <item>A building destroyed by an event, roads flooded, goods granted: the game publishes
	/// news for those, in its own words (see <see cref="GameFeeds"/>).</item>
	/// <item>Goods running low, low fire, no resources in range: the game's alerts
	/// (see <see cref="GameFeeds"/>).</item>
	/// </list>
	/// </summary>
	internal static class SettlementEvents {
		/// <summary>The plague event: the alert list speaks under it.</summary>
		public static EventDef Plague { get; private set; }

		/// <summary>Events that say, the moment it happens, what one of the game's alerts says a
		/// little later. <see cref="GameFeeds"/> leaves that alert out when the event has spoken,
		/// and speaks it under the event's switch when it has not (a save loaded with newcomers
		/// already waiting).</summary>
		public static EventDef Newcomers { get; private set; }
		public static EventDef TraderArrived { get; private set; }
		public static EventDef OrderAvailable { get; private set; }
		public static EventDef BlueprintPick { get; private set; }
		public static EventDef CornerstonePick { get; private set; }

		public static void Register() {
			Time();
			Villagers();
			Orders();
			Trade();
			Glades();
			Buildings();
			Threats();
			Progress();
		}

		// ---- time ----

		private static void Time() {
			GameEvents.Settlement("year", "time", "events.setting.year", e =>
				e.On(GameMB.CalendarService.OnYearChanged, year => e.Say(Loc.T("events.year", new { year }))));

			// The game's own name of the season. The year, raised just before the first season of
			// it, comes first.
			GameEvents.Settlement("season", "time", "events.setting.season", e =>
				e.On(GameMB.CalendarService.OnSeasonChanged, season => GameFeeds.MayPause(e.Say(season.Localize()))));
		}

		// ---- villagers ----

		private static void Villagers() {
			Newcomers = GameEvents.Settlement("newcomers", "villagers", "events.setting.newcomers", e =>
				e.On(GameMB.NewcomersService.OnNewcomersArrival, _ => {
					GameFeeds.Said(Newcomers);
					GameFeeds.MayPause(e.Say(MB.Settings.monitorsConfig.newcomersAlert.Text));
				}));

			// Death, leaving and exile, in the game's words ("Beaver (Woodcutter) has died"), with
			// the game's reason. The game's own news of it is left out of the news feed.
			GameEvents.Settlement("villager_lost", "villagers", "events.setting.villager_lost", e =>
				e.On(GameMB.VillagersService.OnVillagerRemoved, villager => {
					if (villager == null || villager.state.lossType == VillagerLossType.None) return;
					string text = villager.GetLossText();
					string reasonKey = villager.state.lossReasonKey;
					if (reasonKey.IsNotNone()) text = WithDetail(text, MB.TextsService.GetLocaText(reasonKey));
					e.Say(text, PlaceOf(villager));
				}), priority: -10);

			// Off by default: villagers mostly arrive because the player just picked them.
			GameEvents.Settlement("villagers_arrived", "villagers", "events.setting.villagers_arrived", e => {
				var arrived = new List<Villager>();
				e.On(GameMB.VillagersService.OnNewVillager, villager => {
					if (villager == null) return;
					if (arrived.Count == 0)
						e.Defer(() => {
							e.Say(Loc.T("events.villagers.arrived", new { list = CountByRace(arrived) }));
							arrived.Clear();
						});
					arrived.Add(villager);
				});
			}, on: false);
		}

		// "3 Beavers, 2 Humans": the game's own singular and plural names.
		private static string CountByRace(List<Villager> villagers)
			=> string.Join(", ", villagers.GroupBy(v => v.raceModel).Select(group =>
				group.Count() == 1
					? Loc.T("events.count_of", new { count = 1, name = group.Key.displayName.Text })
					: Loc.T("events.count_of", new { count = group.Count(), name = group.Key.pluralName.Text })));

		// Where the game itself points for a lost villager: the last workplace. Failing that, where
		// the villager stood.
		private static Vector2Int? PlaceOf(Villager villager) {
			int work = villager.state.lastWorkId;
			if (work > 0 && GameMB.BuildingsService.HasBuilding(work)) return GameMB.BuildingsService.GetBuilding(work).Field;
			return villager.Position.ToGrid();
		}

		// ---- orders ----

		private static void Orders() {
			OrderAvailable = GameEvents.Settlement("order_available", "orders", "events.setting.order_available", e =>
				e.On(GameMB.OrdersService.OnOrderStarted, _ => {
					GameFeeds.Said(OrderAvailable);
					e.Say(MB.Settings.monitorsConfig.newOrdersAlert.Text);
				}));

			GameEvents.Settlement("order_completed", "orders", "events.setting.order_completed", e =>
				e.On(GameMB.OrdersService.OnOrderCompleted, order => e.Say(Named("events.order.completed", OrderName(order)))), priority: -2);

			// The game's own alert for this stops after the player's first wins, comes late, and is one for
			// all orders together. It is left out of the alerts.
			GameEvents.Settlement("order_ready", "orders", "events.setting.order_ready", e => {
				var ready = new HashSet<OrderState>();
				var saidAt = new Dictionary<OrderState, double>();
				bool known = false;
				e.Every(1, () => {
					if (e.Quiet || e.Starting) return;
					bool old = e.Resumed && !known;
					known = true;
					var orders = GameMB.OrdersService;
					foreach (var order in orders.Orders) {
						if (!orders.WasPicked(order) || !orders.CanComplete(order, MB.Settings.GetOrder(order.model))) {
							ready.Remove(order);
							continue;
						}
						if (!ready.Add(order)) continue;
						// An order for stored goods is ready on and off while the goods are used up and made.
						if (saidAt.TryGetValue(order, out double at) && e.Age - at < 60) continue;
						saidAt[order] = e.Age;
						if (!old) e.Say(Named("events.order.ready", OrderName(order)));
					}
				});
			});

			GameEvents.Settlement("order_failed", "orders", "events.setting.order_failed", e =>
				e.On(GameMB.OrdersService.OnOrderFailed, order => e.Say(Named("events.order.failed", OrderName(order)))));
		}

		private static string OrderName(OrderState order)
			=> order != null && order.model.IsNotNone() ? MB.Settings.GetOrder(order.model).displayName.Text : null;

		// "Order completed: Clay Delivery", or the bare line when the thing has no name.
		private static string Named(string textKey, string name) {
			string text = Loc.T(textKey);
			return string.IsNullOrEmpty(name) ? text : WithDetail(text, name);
		}

		/// <summary>"text: detail". The game ends many of its lines with an exclamation mark or a
		/// full stop, which would sit before the colon: it is dropped.</summary>
		internal static string WithDetail(string text, string detail)
			=> Loc.T("events.with_detail", new { text = text.TrimEnd(' ', '!', '.', ':', '\uFF01', '\u3002', '\uFF1A'), detail });

		// ---- trade ----

		private static void Trade() {
			// The texts of the game's own trader alerts, which then stay out of the alert feed.
			TraderArrived = GameEvents.Settlement("trader_arrived", "trade", "events.setting.trader_arrived", e => {
				e.On(GameMB.TradeService.OnTraderArrived, visit => {
					GameFeeds.Said(TraderArrived);
					GameFeeds.MayPause(e.Say(GameText(MB.Settings.monitorsConfig.traderAlert.key, TraderName(visit)), TradingPost()));
				});
				e.On(GameMB.TradeService.OnExtraTraderAdded, visit => {
					GameFeeds.Said(TraderArrived);
					e.Say(GameText(MB.Settings.monitorsConfig.extraTraderAlert.key, TraderName(visit)), SourceOf(visit));
				});
			});

			GameEvents.Settlement("trader_departed", "trade", "events.setting.trader_departed", e =>
				e.On(GameMB.TradeService.OnTraderDepartured, visit => e.Say(Named("events.trader.departed", TraderName(visit)))));

			// Once for each visit. The time is the one the trader's panel counts down.
			GameEvents.Settlement("trader_leaving", "trade", "events.setting.trader_leaving", e => {
				TraderVisitState warned = null;
				e.Every(0.25, () => {
					var trade = GameMB.TradeService;
					var visit = trade.GetCurrentMainVisit();
					if (e.Starting || visit == warned || !trade.IsMainTraderInTheVillage()) return;
					float left = trade.GetStayingTimeLeft(visit);
					if (left <= 0f || left > WarnBefore) return;
					warned = visit;
					e.Say(Loc.T("events.trader.leaving", new { trader = TraderName(visit), time = MB.RichTextService.GetMinSecTimer(left) }), TradingPost());
				});
			});

			GameEvents.Settlement("expedition", "trade", "events.setting.expedition", e =>
				e.On(GameMB.GameBlackboardService.OnPortExpeditionStarted, port => e.Say(Loc.T("events.expedition.departed"), port.Field)));
		}

		// How long before it happens a warning is given, in the game's seconds.
		private const float WarnBefore = 30f;

		private static string TraderName(TraderVisitState visit)
			=> visit == null ? null : GameMB.TradeService.GetTrader(visit)?.displayName.Text;

		/// <summary>The building an extra trader came through: where the game's alert of it points.</summary>
		internal static Vector2Int? SourceOf(TraderVisitState visit)
			=> visit != null && GameMB.BuildingsService.HasBuilding(visit.sourceId)
				? GameMB.BuildingsService.GetBuilding(visit.sourceId).Field
				: (Vector2Int?)null;

		/// <summary>The trading post, where the game's alert of the main trader points.</summary>
		internal static Vector2Int? TradingPost() {
			foreach (var post in GameMB.BuildingsService.TradingPosts.Values)
				if (post.IsFinished()) return post.Field;
			return null;
		}

		/// <summary>One of the game's own texts with its arguments filled in, as the game does it.</summary>
		internal static string GameText(string key, params object[] args) {
			string text = MB.TextsService.GetLocaText(key);
			try {
				return string.Format(text, args);
			} catch (FormatException) {
				return text; // a translation with other placeholders than the English: say it unfilled
			}
		}

		// ---- glades and their events ----

		private static void Glades() {
			GladeReveal.Register();

			GameEvents.Settlement("relic_resolved", "glades", "events.setting.relic_resolved", e =>
				e.On(GameMB.GameBlackboardService.OnRelicResolved, relic =>
					e.Say(Loc.T("events.relic.resolved", new { relic = relic.DisplayName }), relic.Field)));

			// A glade event left alone grows worse on a timer, and the game has no observable for
			// it: its panel only shows the countdown. So the tiers are watched.
			GameEvents.Settlement("relic_threat", "glades", "events.setting.relic_threat", e => {
				var known = new Dictionary<int, KeyValuePair<int, int>>();
				// Lines held back: the effects a tier applies often publish news themselves ("A
				// Blood Flower appeared nearby!"), up to a second or so after the tier changed.
				// That news is then the game's line for it. Each line waits; news published since
				// just before the change drops it.
				var held = new List<KeyValuePair<double, System.Action>>();
				bool first = true;
				double lastLook = UnityEngine.Time.unscaledTimeAsDouble;
				e.Every(0.25, () => {
					double now = UnityEngine.Time.unscaledTimeAsDouble;
					for (int i = held.Count - 1; i >= 0; i--) {
						double since = held[i].Key;
						if (GameFeeds.NewsEnabled && GameFeeds.LastNewsAt >= since) held.RemoveAt(i);
						else if (now - since >= RelicNewsWait) { held[i].Value(); held.RemoveAt(i); }
					}
					double changedAfter = lastLook;
					lastLook = now;
					var live = new HashSet<int>();
					foreach (var relic in GameMB.BuildingsService.Relics.Values) {
						if (!relic.model.hasDynamicEffects) continue;
						live.Add(relic.Id);
						var state = new KeyValuePair<int, int>(relic.state.currentDynamicEffect, relic.state.continuousTicks);
						bool seen = known.TryGetValue(relic.Id, out var before);
						known[relic.Id] = state;
						// A relic first seen (the glade just opened, or the save just loaded) is a baseline.
						if (first || !seen || relic.state.investigationFinished) continue;
						// A continuous last tier is applied again and again: the game steps the
						// index back and counts the tick.
						int tier = state.Value > before.Value ? state.Key + 1 : state.Key > before.Key ? state.Key : -1;
						if (tier < 0 || tier >= relic.model.effectsTiers.Length) continue;
						string effects = EffectsOf(relic, tier);
						string text = effects.Length > 0
							? Loc.T("events.relic.threat", new { relic = relic.DisplayName, effects })
							: Loc.T("events.relic.threat.bare", new { relic = relic.DisplayName });
						var place = relic.Field;
						held.Add(new KeyValuePair<double, System.Action>(changedAfter, () => e.Say(text, place)));
					}
					first = false;
					foreach (int gone in known.Keys.Where(id => !live.Contains(id)).ToList()) known.Remove(gone);
				});
			});

			// Once before each strike. A threat that comes back every minute or sooner is warned of
			// the first time only, and one that strikes sooner than the warning after its glade opens
			// is not warned of: the reveal has only just been said.
			GameEvents.Settlement("relic_warning", "glades", "events.setting.relic_warning", e => {
				var ahead = new HashSet<int>();  // relics whose next strike has not been warned of
				var warned = new HashSet<int>(); // relics warned of at least once
				bool first = true;               // a strike already close when the save loads is warned of
				e.Every(0.25, () => {
					if (e.Starting) return;
					foreach (var relic in GameMB.BuildingsService.Relics.Values) {
						if (!relic.model.hasDynamicEffects || relic.state.investigationFinished || relic.IsLastDynamicEffectReached()) continue;
						float left = relic.state.nextDynamicEffectChange - GameMB.GameTime;
						if (first || left > WarnBefore) ahead.Add(relic.Id);
						if (left <= 0f || left > WarnBefore || !ahead.Remove(relic.Id)) continue;
						if (!warned.Add(relic.Id) && relic.GetNextDynamicEffectsInterval() <= 2 * WarnBefore) continue;
						string effects = EffectsOf(relic, relic.state.currentDynamicEffect + 1);
						string time = MB.RichTextService.GetMinSecTimer(left);
						e.Say(effects.Length > 0
							? Loc.T("events.relic.warning", new { relic = relic.DisplayName, time, effects })
							: Loc.T("events.relic.warning.bare", new { relic = relic.DisplayName, time }), relic.Field);
					}
					first = false;
				});
			}, priority: -5);

			// The start is said in the game's words when it has published news of the chase, which
			// it does just before raising this event, in the same call. That news item then
			// belongs to this event and stays out of the news feed.
			GameEvents.Settlement("reward_chase", "glades", "events.setting.reward_chase", e => {
				e.On(GameMB.GameBlackboardService.OnRewardChaseStarted, glade => {
					var news = GameFeeds.TakeNewsOfThisFrame();
					if (news == null) e.Say(Loc.T("events.chase.started"), GameMB.GladesService.GetCenterField(glade));
					else e.Say(news.content, GameFeeds.PlaceOf(news.broadcaster) ?? GameMB.GladesService.GetCenterField(glade), news.description);
				});
				e.On(GameMB.GameBlackboardService.OnRewardChaseEnded, glade =>
					e.Say(Loc.T("events.chase.ended"), GameMB.GladesService.GetCenterField(glade)));
			});

			// Effects that point at a place under the fog. The game keeps what it has revealed in
			// lists; a longer list is a new place, and the request subjects fire even when
			// nothing was left to reveal.
			GameEvents.Settlement("markers", "glades", "events.setting.markers", e => {
				var effects = GameMB.StateService.Effects;
				Watch(e, effects.revealedGrassLocations, "events.marker.soil");
				Watch(e, effects.revealedSpringsLocations, "events.marker.spring");
				Watch(e, effects.revealedRelicsByTagLocations, "events.marker.relic");
				// The game asks for the highlight again each time the building that gives it is
				// selected: a relic is said once.
				var highlighted = new HashSet<Vector2Int>();
				e.On(GameMB.RelicsService.OnRelicsHighlightRequested, request => {
					var relic = GameMB.RelicsService.FindRelicFor(request);
					if (relic == null || !highlighted.Add(relic.field)) return;
					e.Say(Loc.T("events.marker.highlighted", new { relic = MB.Settings.GetRelic(relic.name).displayName.Text }), relic.field);
				});
			});
		}

		// The effects of one step of a glade event's threat. An effect is often named after the event
		// itself: only the other names add anything.
		private static string EffectsOf(Relic relic, int tier)
			=> string.Join(", ", relic.model.effectsTiers[tier].effect
				.Select(effect => effect.DisplayName)
				.Where(name => !string.IsNullOrEmpty(name) && name != relic.DisplayName).Distinct());

		private static void Watch(EventScope e, List<Vector2Int> places, string textKey) {
			int known = places.Count;
			e.Every(0.5, () => {
				for (int i = known; i < places.Count; i++) e.Say(Loc.T(textKey), places[i]);
				known = places.Count;
			});
		}

		// How long a glade event's threat line waits for the game's own news of it, in seconds
		// from just before the tier changed. The game was heard publishing it up to 3.6 seconds
		// after the change.
		private const double RelicNewsWait = 4.5;

		// ---- buildings ----

		private static void Buildings() {
			// Only what builders finished. The game raises the same subject for everything it
			// creates complete (the relics of a glade, a ruin, a spawned building), and for those
			// the "placed" event comes after "finished", not before. Roads and farm fields are
			// left out: they are one building per tile.
			GameEvents.Settlement("construction", "buildings", "events.setting.construction", e => {
				var sites = new HashSet<int>(GameMB.BuildingsService.Constructions.Keys);
				e.On(GameMB.GameBlackboardService.BuildingPlaced, building => sites.Add(building.Id));
				e.On(GameMB.GameBlackboardService.FinishedBuildingRemoved, building => sites.Remove(building.Id));
				e.On(GameMB.GameBlackboardService.UnfinishedBuildingRemoved, building => sites.Remove(building.Id));
				e.On(GameMB.GameBlackboardService.BuildingFinished, building => {
					if (!sites.Remove(building.Id) || building is Road || building is Farmfield) return;
					e.Say(Loc.T("events.construction.complete", new { building = building.DisplayName }), building.Field);
				});
			});

			// The main hearth going out is said in the game's own words, which are also its news
			// of it; that news is left out of the news feed.
			GameEvents.Settlement("hearth_fire", "buildings", "events.setting.hearth_fire", e => {
				e.On(GameMB.GameBlackboardService.OnHearthIgnited, hearth =>
					e.Say(Loc.T("events.hearth.ignited", new { hearth = hearth.DisplayName }), hearth.Field));
				e.On(GameMB.GameBlackboardService.OnHearthDiedDown, hearth =>
					e.Say(hearth.IsMainHearth()
						? MB.TextsService.GetLocaText(GameFeeds.HearthDownKey)
						: Loc.T("events.hearth.out", new { hearth = hearth.DisplayName }), hearth.Field));
			}, priority: -10);

			GameEvents.Settlement("hearth_level", "buildings", "events.setting.hearth_level", e => {
				e.On(GameMB.GameBlackboardService.OnHubLeveledUp, hearth => e.Say(HubLevel(hearth, "events.hearth.level_up"), hearth.Field));
				e.On(GameMB.GameBlackboardService.OnHubLeveledDown, hearth => e.Say(HubLevel(hearth, "events.hearth.level_down"), hearth.Field));
			});

			// A pick at the Forsaken Altar during the storm: it is lost when the storm ends. The
			// game shows only an icon over the altar (AltarIndicatorController), by this same rule.
			GameEvents.Settlement("altar_pick", "buildings", "events.setting.altar_pick", e => {
				bool waiting = AltarPickWaiting();
				void Look() {
					bool now = AltarPickWaiting();
					if (now && !waiting) {
						var altar = GameMB.BuildingsService.Altars.Values.First(a => a.IsFinished());
						e.Say(Loc.T("events.altar.pick", new { altar = altar.DisplayName }), altar.Field);
					}
					waiting = now;
				}
				e.On(GameMB.CalendarService.OnSeasonChanged, _ => e.Defer(Look));
				e.On(GameMB.AltarService.OnPickChanged, _ => e.Defer(Look));
				e.On(GameMB.GameBlackboardService.AltarFinished, _ => e.Defer(Look));
			});

			GameEvents.Settlement("hearth_corrupted", "buildings", "events.setting.hearth_corrupted", e =>
				e.On(GameMB.GameBlackboardService.OnHearthCorrupted, hearth =>
					e.Say(Loc.T("events.hearth.corrupted", new { hearth = hearth.DisplayName }), hearth.Field)), priority: -10);

			// A sacrifice the game stopped because the good ran out. One the player stops leaves
			// goods in storage, and is not announced.
			GameEvents.Settlement("sacrifice", "buildings", "events.setting.sacrifice", e => {
				var burning = new HashSet<string>();
				bool first = true;
				e.Every(0.5, () => {
					var now = new HashSet<string>();
					foreach (var hearth in GameMB.BuildingsService.Hearths.Values) {
						foreach (var recipe in hearth.state.sacrificeRecipes) {
							string id = hearth.Id + ":" + recipe.model;
							if (recipe.active && recipe.level > 0) {
								now.Add(id);
								continue;
							}
							if (first || !burning.Contains(id)) continue;
							var good = hearth.GetModel(recipe).goodPerMin;
							if (GameMB.StorageService.GetAmount(good.Name) > 0) continue;
							e.Say(Loc.T("events.sacrifice.stopped", new { good = MB.Settings.GetGood(good.Name).displayName.Text }), hearth.Field);
						}
					}
					burning = now;
					first = false;
				});
			});

			// A production building whose workers have nothing to do. The kinds the game has its
			// own "nothing in range" alert for are left to that alert. A building that flickers
			// between idle and working is said once a minute at most.
			GameEvents.Settlement("idle", "buildings", "events.setting.idle", e => {
				var idle = new HashSet<int>();
				var saidAt = new Dictionary<int, double>();
				bool first = true;
				e.Every(1, () => {
					var now = new HashSet<int>();
					foreach (var building in GameMB.BuildingsService.Buildings.Values) {
						if (!(building is ProductionBuilding production) || !production.IsFinished() || !production.IsIdle) continue;
						if (building is Camp || building is Mine || building is FishingHut || building is GathererHut || building is Farm) continue;
						now.Add(building.Id);
						if (first || idle.Contains(building.Id)) continue;
						if (saidAt.TryGetValue(building.Id, out double at) && e.Age - at < 60) continue;
						saidAt[building.Id] = e.Age;
						e.Say(Loc.T("events.building.idle", new { building = building.DisplayName }), building.Field);
					}
					idle = now;
					first = false;
				});
			});
		}

		// "Ancient Hearth: Encampment", the game's name of the hub level reached.
		private static string HubLevel(Hearth hearth, string textKey) {
			int index = hearth.state.hubIndex;
			var tiers = MB.Settings.hubsTiers;
			if (index < 0 || index >= tiers.Length) return Loc.T("events.hearth.level_none", new { hearth = hearth.DisplayName });
			return Loc.T(textKey, new { hearth = hearth.DisplayName, level = tiers[index].displayName.Text });
		}

		// ---- threats ----

		private static void Threats() {
			GameEvents.Settlement("hostility", "threats", "events.setting.hostility", e => {
				e.On(GameMB.HostilityService.OnLevelUp, level => e.Say(Loc.T("events.hostility.up", new { level })));
				e.On(GameMB.HostilityService.OnLevelDown, level => e.Say(Loc.T("events.hostility.down", new { level })));
			});

			// The Queen's impatience creeps up all the time: each whole point reached is said.
			GameEvents.Settlement("impatience", "threats", "events.setting.impatience", e => {
				int known = Mathf.FloorToInt(GameMB.ReputationService.ReputationPenalty.Value);
				e.Every(1, () => {
					int now = Mathf.FloorToInt(GameMB.ReputationService.ReputationPenalty.Value);
					if (now > known)
						e.Say(Loc.T("events.impatience", new { value = now, max = GameMB.ReputationService.GetReputationPenaltyToLoose() }));
					known = now;
				});
			});

			// The start of a Sealed Forest plague comes from the game's alert of it, in its words
			// (GameFeeds speaks it under this event). The end has no alert.
			Plague = GameEvents.Settlement("plague", "threats", "events.setting.plague", e => {
				bool active = PlagueActive();
				e.On(GameMB.CalendarService.OnSeasonChanged, _ => e.Defer(() => {
					bool now = PlagueActive();
					if (active && !now) e.Say(Loc.T("events.plague.ended"));
					active = now;
				}));
			});

			// The game's own blight alert comes only once the cysts are enough to corrupt the hearth.
			// Cysts an effect spawns come with news of the game's own, in the same frame: then the
			// news is the line.
			GameEvents.Settlement("blight_cyst", "threats", "events.setting.blight_cyst", e =>
				e.On(GameMB.GameBlackboardService.OnBlightCystSpawned, cyst => {
					var building = cyst.GetComponentInParent<Building>();
					string text = building == null
						? Loc.T("events.blight.cyst")
						: Loc.T("events.blight.cyst.on", new { building = building.DisplayName });
					Vector2Int place = building != null ? building.Field : cyst.transform.position.ToGrid();
					int frame = UnityEngine.Time.frameCount;
					e.Defer(() => {
						if (GameFeeds.NewsEnabled && GameFeeds.LastNewsFrame == frame) return;
						e.Say(text, place);
					});
				}));
		}

		private static bool AltarPickWaiting()
			=> GameMB.CalendarService.Season == Season.Storm && GameMB.AltarService.HasActivePick()
				&& GameMB.BuildingsService.Altars.Values.Any(altar => altar.IsFinished());

		private static bool PlagueActive() {
			var seal = GameMB.StateService.SealGame;
			return seal != null && seal.currentEffect.IsNotNone();
		}

		// ---- progress ----

		private static void Progress() {
			// The game raises this for gains only. Whole steps: reputation from resolve trickles in
			// by hundredths.
			GameEvents.Settlement("reputation", "progress", "events.setting.reputation", e => {
				e.On(GameMB.ReputationService.OnReputationChanged, change => {
					if (change.amount < 0.1f) return;
					e.Say(Loc.T("events.reputation.gained", new { amount = change.amount.ToString("0.#", System.Globalization.CultureInfo.CurrentCulture) }));
				});
				// The game is won or lost: the result popup opens and its screen says so. What led
				// to it in the same moment (the last reputation, a pick it unlocked) is not said
				// after the result.
				e.On(GameMB.ReputationService.OnGameResult, _ => GameEvents.Hush(1));
			}, priority: -1);

			// A blueprint to pick: the count of rewards waiting went up. The game's own words for it.
			BlueprintPick = GameEvents.Settlement("blueprint_pick", "progress", "events.setting.blueprint_pick", e => {
				int known = -1;
				e.On(GameMB.ReputationRewardsService.RewardsToCollect, waiting => {
					if (known >= 0 && waiting > known) {
						GameFeeds.Said(BlueprintPick);
						e.Say(MB.Settings.monitorsConfig.reputationRewardsAlert.Text);
					}
					known = waiting;
				});
			}, priority: 5);

			CornerstonePick = GameEvents.Settlement("cornerstone_pick", "progress", "events.setting.cornerstone_pick", e =>
				e.On(GameMB.CornerstonesService.OnPicksChanged, _ => {
					if (GameMB.CornerstonesService.GetCurrentPick() == null) return;
					GameFeeds.Said(CornerstonePick);
					e.Say(MB.Settings.monitorsConfig.seasonRewardsAlert.Text);
				}), priority: 5);

		}
	}
}
