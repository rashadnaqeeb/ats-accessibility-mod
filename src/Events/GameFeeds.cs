using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ATSAccessibility.Events.Core;
using Eremite;
using Eremite.Buildings;
using Eremite.Characters.Villagers;
using Eremite.MapObjects;
using Eremite.Model;
using Eremite.Services.Monitors;
using UnityEngine;

namespace ATSAccessibility.Events {
	/// <summary>
	/// The two lists the game itself keeps on the HUD: alerts (standing conditions: low food, a
	/// camp with nothing in range, orders ready) and news (things that happened: a building
	/// destroyed by an event, roads flooded, goods granted). Both are passed through in the game's
	/// own words, each with the place the game would focus on a click. An item's longer
	/// description is kept in the history and not spoken.
	///
	/// An alert or a news item that another event already says is left out here, so nothing is
	/// said twice and each topic has one switch:
	/// <list type="bullet">
	/// <item>alerts for newcomers, the trader, new orders and the two picks: their own events say
	/// the same text the moment it happens, and the game's alert follows a second later;</item>
	/// <item>the plague alert is spoken under the plague event;</item>
	/// <item>news of a lost villager and of the main hearth going out: their own events;</item>
	/// <item>news of a reward chase is spoken under the reward chase event.</item>
	/// </list>
	/// </summary>
	internal static class GameFeeds {
		/// <summary>The game's text key for the main hearth going out, used both for its news and
		/// by the hearth event.</summary>
		public const string HearthDownKey = "GameAlerts_HearthDown_Alert";

		// The game needs about a second after a load to raise the alerts of everything that is
		// already true. Those are said as one line; later ones one by one.
		private const double StandingSeconds = 4;

		private static int _chaseFrame = -1;
		private static bool _chaseTaken;

		public static void Register() {
			GameEvents.Settlement("alerts", "game", "events.setting.alerts", Alerts, priority: 10, repeatSeconds: 60);
			GameEvents.Settlement("news", "game", "events.setting.news", News, priority: 10, repeatSeconds: 5);
		}

		// ---- alerts ----

		private static void Alerts(EventScope e) {
			var seen = new HashSet<MonitorAlert>();
			var standing = new List<MonitorAlert>();
			bool summarized = false;
			List<MonitorAlert> live = null; // the game's own list: the same object on every change
			e.On(GameMB.MonitorsService.Alerts, alerts => {
				live = alerts;
				foreach (var alert in alerts) {
					if (alert == null || alert.dismissed || string.IsNullOrEmpty(alert.text) || !seen.Add(alert)) continue;
					if (!summarized) standing.Add(alert);
					else Announce(e, alert);
				}
				seen.IntersectWith(alerts); // an alert that is gone comes back as a new object
			});
			e.Every(0.5, () => {
				if (summarized || e.Age < StandingSeconds) return;
				summarized = true;
				var still = standing.Where(alert => live != null && live.Contains(alert) && !alert.dismissed).ToList();
				standing.Clear();
				if (still.Count == 1) {
					e.Say(still[0].text, PlaceOf(still[0]), still[0].description);
					return;
				}
				if (still.Count == 0) return;
				foreach (var alert in still) e.Keep(alert.text, PlaceOf(alert), alert.description);
				e.SayUnkept(Loc.T("events.alerts.standing", new { list = string.Join(", ", still.Select(alert => alert.text)) }));
			});
		}

		private static void Announce(EventScope e, MonitorAlert alert) {
			var monitor = MonitorOf(alert);
			if (monitor is NewcomersMonitor || monitor is TraderMonitor || monitor is ExtraTradersMonitor
				|| monitor is NewOrdersMonitor || monitor is SeasonRewardsMonitor || monitor is ReputationRewardsMonitor) return;
			if (monitor is SealPlaguesMonitor) {
				// What the plague does is in the description: say it.
				string text = string.IsNullOrEmpty(alert.description)
					? alert.text
					: Loc.T("events.with_detail", new { text = alert.text, detail = alert.description });
				e.SayAs(SettlementEvents.Plague, text);
				return;
			}
			e.Say(alert.text, PlaceOf(alert), alert.description);
		}

		// The monitor that raised an alert is the object its click handler belongs to.
		private static GameMonitor MonitorOf(MonitorAlert alert) => alert.clickCallback?.Target as GameMonitor;

		// Where a click on the alert would take the camera: the building the alert is about. The
		// monitors that watch buildings keep the pairing themselves.
		private static Vector2Int? PlaceOf(MonitorAlert alert) {
			switch (MonitorOf(alert)) {
				case CampsMonitor m: return Owner(m.current, alert)?.Field;
				case HearthsMonitor m: return Owner(m.current, alert)?.Field;
				case FishingHutsMonitor m: return Owner(m.current, alert)?.Field;
				case MinesMonitor m: return Owner(m.current, alert)?.Field;
				case FarmsMonitor m: return Owner(m.current, alert)?.Field;
				case GathererHutsMonitor m: return Owner(m.current, alert)?.Field;
				case RelicsMonitor m: return Owner(m.current, alert)?.Field;
				case TraderMonitor _:
				case ExtraTradersMonitor _:
					return GameMB.BuildingsService.TradingPosts.Values.FirstOrDefault(post => post.IsFinished())?.Field;
				default: return null;
			}
		}

		private static T Owner<T>(Dictionary<T, MonitorAlert> current, MonitorAlert alert) where T : Building {
			foreach (var pair in current)
				if (ReferenceEquals(pair.Value, alert)) return pair.Key;
			return null;
		}

		// ---- news ----

		/// <summary>The reward chase event has just seen a chase start: news published in this
		/// same frame is the game's line for it.</summary>
		public static void ExpectChaseNews() {
			_chaseFrame = Time.frameCount;
			_chaseTaken = false;
		}

		/// <summary>Whether the game's news stood in for the chase's start.</summary>
		public static bool TakeChaseNews() => _chaseTaken;

		private static void News(EventScope e) {
			_chaseFrame = -1;
			HashSet<News> seen = null;
			e.On(GameMB.NewsService.News, list => {
				// The list as it is when the settlement loads is not news.
				if (seen == null) {
					seen = new HashSet<News>(list);
					return;
				}
				foreach (var news in list) {
					if (news == null || !seen.Add(news) || string.IsNullOrEmpty(news.content)) continue;
					Vector2Int? place = PlaceOf(news.broadcaster);
					if (Time.frameCount == _chaseFrame && !_chaseTaken && news.broadcaster is RemoteBroadcaster) {
						_chaseTaken = true;
						e.SayAs(SettlementEvents.RewardChase, news.content, place, news.description);
						continue;
					}
					if (SaidByItsOwnEvent(news)) continue;
					e.Say(news.content, place, news.description);
				}
				seen.IntersectWith(list);
			});
		}

		private static bool SaidByItsOwnEvent(News news) {
			if (news.broadcaster is Hearth && news.content == MB.TextsService.GetLocaText(HearthDownKey)) return true;
			// A villager's loss: the villager is still in the list, no longer alive, and the news
			// is its own loss text.
			foreach (var villager in GameMB.VillagersService.Villagers.Values)
				if (!villager.state.isAlive && villager.state.lossType != VillagerLossType.None && villager.GetLossText() == news.content)
					return true;
			return false;
		}

		private static Vector2Int? PlaceOf(IBroadcaster broadcaster) {
			switch (broadcaster) {
				case Building building: return building.Field;
				case Spring spring: return spring.Field;
				case RemoteBroadcaster remote: return ClosurePlace(remote);
				default: return null;
			}
		}

		// Most news points at a tile through a RemoteBroadcaster, whose click handler is a closure:
		// the tile is a field of a class the compiler generated, which no code can name. Reflection
		// is the only way to read it. Calling the handler instead would move the camera, and for
		// some news open a panel.
		private static Vector2Int? ClosurePlace(RemoteBroadcaster remote) {
			object closure = remote.onFocus?.Target;
			if (closure == null) return null;
			foreach (var field in closure.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) {
				object value = field.GetValue(closure);
				if (value is Vector2Int place) return place;
				if (value is Building building) return building.Field;
			}
			return null;
		}
	}
}
