using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ATSAccessibility.Events.Core;
using ATSAccessibility.Screens.Guidance;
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
	/// description is kept in the history and not spoken; one that explains the mouse is replaced
	/// (<see cref="OperatingTexts"/>).
	///
	/// An alert or a news item that another event says is not said twice, and each topic has one
	/// switch:
	/// <list type="bullet">
	/// <item>alerts for newcomers, the trader, new orders and the two picks: their own events say
	/// the same text the moment it happens, and the game's alert follows later. The alert is left
	/// out when its event has spoken; when it has not (a save loaded with newcomers already
	/// waiting), the alert is spoken under that event's switch;</item>
	/// <item>the alerts for orders ready to deliver: their own event says each order;</item>
	/// <item>the plague alert is spoken under the plague event;</item>
	/// <item>news of a lost villager and of the main hearth going out: their own events;</item>
	/// <item>news of a reward chase is taken by the reward chase event;</item>
	/// <item>the game's "paused" news, published when one of its autopause options stops the
	/// game, is not a line of its own when the mod says the same moment (a season, a glade,
	/// newcomers, the trader) or the game has other news of it: its words are wrapped around that
	/// line, "paused: Dangerous glade revealed: ...". With nothing else to say it, it is spoken as
	/// it is;</item>
	/// <item>a glade event growing worse and blight cysts spawning stay silent when the game
	/// published news in the same moment: the news is the game's line for it.</item>
	/// </list>
	/// </summary>
	internal static class GameFeeds {
		/// <summary>The game's text key for the main hearth going out, used both for its news and
		/// by the hearth event.</summary>
		public const string HearthDownKey = "GameAlerts_HearthDown_Alert";

		// The game needs about a second after a load to raise the alerts of everything that is
		// already true. Those are said as one line; later ones one by one.
		private const double StandingSeconds = 4;

		/// <summary>The game's text key for its autopause news: a format that wraps the reason.</summary>
		private const string PauseKey = "GameAlerts_AutoPause_Prefix";

		// For each event that has spoken, how many of its alerts are still to come.
		private static readonly Dictionary<EventDef, int> _said = new Dictionary<EventDef, int>();

		// News published and not spoken yet: an event the game raises right after publishing may
		// take it, and the game's "paused" notice may be wrapped around it.
		private sealed class Fresh {
			public News News;
			public int Frame;
			public string Text;
			public bool Pause;
		}

		private static readonly List<Fresh> _fresh = new List<Fresh>();
		// A line of the mod's from this frame that the game may still publish its pause for.
		private static EventLine _pausable;
		private static int _pausableFrame = -1;
		private static EventDef _news;

		/// <summary>The frame and the moment the game last published news that is spoken as news.</summary>
		public static int LastNewsFrame { get; private set; } = -1;
		public static double LastNewsAt { get; private set; } = double.MinValue;

		/// <summary>Whether the player hears the game's news at all.</summary>
		public static bool NewsEnabled => GameEvents.Enabled(_news);

		/// <summary>Forget everything held between frames (module Dispose).</summary>
		public static void Reset() {
			_said.Clear();
			_fresh.Clear();
			_claimFrames.Clear();
			_claimed.Clear();
			_pausable = null;
			_pausableFrame = -1;
			_news = null;
			LastNewsFrame = -1;
			LastNewsAt = double.MinValue;
		}

		public static void Register() {
			GameEvents.Settlement("alerts", "game", "events.setting.alerts", Alerts, priority: 10, repeatSeconds: 60);
			_news = GameEvents.Settlement("news", "game", "events.setting.news", News, priority: 10, repeatSeconds: 5);
		}

		// ---- alerts ----

		/// <summary>An event has just said what its alert will say: leave that alert out.</summary>
		public static void Said(EventDef def) {
			if (def == null) return;
			_said.TryGetValue(def, out int times);
			_said[def] = times + 1;
		}

		private static bool TakeSaid(EventDef def) {
			if (!_said.TryGetValue(def, out int times) || times <= 0) return false;
			_said[def] = times - 1;
			return true;
		}

		private static void Alerts(EventScope e) {
			_said.Clear();
			var seen = new HashSet<MonitorAlert>();
			var standing = new List<MonitorAlert>();
			bool summarized = false;
			List<MonitorAlert> live = null; // the game's own list: the same object on every change
			e.On(GameMB.MonitorsService.Alerts, alerts => {
				live = alerts;
				foreach (var alert in alerts) {
					if (alert == null || alert.dismissed || string.IsNullOrEmpty(alert.text) || !seen.Add(alert)) continue;
					// Their own event says each order.
					if (MonitorOf(alert) is CompletedOrdersMonitor || MonitorOf(alert) is CompletedTimedOrdersMonitor) continue;
					if (!summarized) standing.Add(alert);
					else Announce(e, alert);
				}
				seen.IntersectWith(alerts); // an alert that is gone comes back as a new object
			});
			e.Every(0.5, () => {
				if (summarized || e.Age < StandingSeconds || e.Quiet) return;
				summarized = true;
				if (e.Resumed) return;
				var still = standing.Where(alert => live != null && live.Contains(alert) && !alert.dismissed).ToList();
				standing.Clear();
				if (still.Count == 1) {
					e.Say(still[0].text, PlaceOf(still[0]), OperatingTexts.Alert(still[0]));
					return;
				}
				if (still.Count == 0) return;
				foreach (var alert in still) e.Keep(alert.text, PlaceOf(alert), OperatingTexts.Alert(alert));
				e.SayUnkept(Loc.T("events.alerts.standing", new { list = string.Join(", ", still.Select(alert => alert.text)) }));
			});
		}

		private static void Announce(EventScope e, MonitorAlert alert) {
			var monitor = MonitorOf(alert);
			var owner = OwnerOf(monitor);
			if (owner != null) {
				if (!TakeSaid(owner)) e.SayAs(owner, alert.text, PlaceOf(alert), OperatingTexts.Alert(alert));
				return;
			}
			if (monitor is SealPlaguesMonitor) {
				// What the plague does is in the description: say it.
				string text = string.IsNullOrEmpty(alert.description)
					? alert.text
					: SettlementEvents.WithDetail(alert.text, alert.description);
				e.SayAs(SettlementEvents.Plague, text, PlaceOf(alert));
				return;
			}
			e.Say(alert.text, PlaceOf(alert), OperatingTexts.Alert(alert));
		}

		// The event that says what this monitor's alert says, if there is one.
		private static EventDef OwnerOf(GameMonitor monitor) {
			switch (monitor) {
				case NewcomersMonitor _: return SettlementEvents.Newcomers;
				case TraderMonitor _:
				case ExtraTradersMonitor _: return SettlementEvents.TraderArrived;
				case NewOrdersMonitor _: return SettlementEvents.OrderAvailable;
				case SeasonRewardsMonitor _: return SettlementEvents.CornerstonePick;
				case ReputationRewardsMonitor _: return SettlementEvents.BlueprintPick;
				default: return null;
			}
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
				case ExtraTradersMonitor m: return SettlementEvents.SourceOf(Owner(m.current, alert));
				case TraderMonitor _: return SettlementEvents.TradingPost();
				case BlightMonitor _: return First(GameMB.BuildingsService.Hearths.Values);
				case NoFirekeeperMonitor _: return First(GameMB.BuildingsService.Hearths.Values);
				case PortMonitor _: return First(GameMB.BuildingsService.Ports.Values);
				case DeadlyHostilityMonitor m: return m.FindBestWoodcutters()?.Field;
				case SealPlaguesMonitor _: return First(GameMB.BuildingsService.Seals.Values);
				default: return null;
			}
		}

		// The first of a kind of building, as the monitors that point at one do.
		private static Vector2Int? First<T>(IEnumerable<T> buildings) where T : Building {
			foreach (var building in buildings) return building.Field;
			return null;
		}

		private static T Owner<T>(Dictionary<T, MonitorAlert> current, MonitorAlert alert) where T : class {
			foreach (var pair in current)
				if (ReferenceEquals(pair.Value, alert)) return pair.Key;
			return null;
		}

		// ---- news ----

		/// <summary>The news item the game published just now, in this frame, for an event it is
		/// raising right after: the event says it and the news feed does not. Null when the game
		/// published none.</summary>
		public static News TakeNewsOfThisFrame() {
			for (int i = _fresh.Count - 1; i >= 0; i--) {
				if (_fresh[i].Frame != Time.frameCount) break;
				if (_fresh[i].Pause) continue;
				var news = _fresh[i].News;
				_fresh.RemoveAt(i);
				return news;
			}
			return null;
		}

		/// <summary>A line of the mod's for a moment the game may autopause at (a season, a glade,
		/// newcomers, the trader arriving). The game publishes its "paused" news in the same call,
		/// before or after the mod hears of the moment: either way the notice is wrapped around
		/// this line and is no line of its own.</summary>
		public static void MayPause(EventLine line) {
			if (line == null) return;
			for (int i = _fresh.Count - 1; i >= 0; i--) {
				if (_fresh[i].Frame != Time.frameCount) break;
				if (!_fresh[i].Pause) continue;
				_fresh.RemoveAt(i);
				line.Text = Paused(line.Text);
				return;
			}
			_pausable = line;
			_pausableFrame = Time.frameCount;
		}

		// The game's notice with another line in place of its own reason.
		private static string Paused(string text) => ATSAccessibility.UI.Tooltips.GameData.Text(PauseKey, text);

		// The autopause news is the prefix format around one of the game's reasons, and points nowhere.
		private static bool IsPause(News news) {
			if (news.broadcaster != null) return false;
			string format = MB.TextsService.GetLocaText(PauseKey);
			int hole = format.IndexOf("{0}", System.StringComparison.Ordinal);
			if (hole < 0) return false;
			string head = format.Substring(0, hole), tail = format.Substring(hole + 3);
			return head.Length + tail.Length > 0 && news.content.Length > head.Length + tail.Length
				&& news.content.StartsWith(head, System.StringComparison.Ordinal)
				&& news.content.EndsWith(tail, System.StringComparison.Ordinal);
		}

		// Frames an event has claimed the news of, and the news claimed so far.
		private static readonly HashSet<int> _claimFrames = new HashSet<int>();
		private static readonly List<Fresh> _claimed = new List<Fresh>();

		/// <summary>Everything the game publishes in this frame belongs to the line an event is
		/// building (a glade's reveal: the game's autopause and the rewards granted come in the
		/// same frame, before or after the event hears of it). News of this frame already waiting
		/// is taken too. Collect it with <see cref="TakeClaimed"/>.</summary>
		public static void ClaimThisFrame() {
			int frame = Time.frameCount;
			if (!_claimFrames.Add(frame)) return;
			for (int i = 0; i < _fresh.Count; i++) {
				if (_fresh[i].Frame != frame) continue;
				_claimed.Add(_fresh[i]);
				_fresh.RemoveAt(i--);
			}
			if (_pausable != null && _pausableFrame == frame) _pausable = null;
		}

		/// <summary>The news claimed since the last call: whether the game paused, and the texts of
		/// the rest, in the order published. Ends the claim.</summary>
		public static bool TakeClaimed(List<string> texts) {
			bool paused = false;
			foreach (var fresh in _claimed) {
				if (fresh.Pause) paused = true;
				else if (!texts.Contains(fresh.Text)) texts.Add(fresh.Text);
			}
			_claimed.Clear();
			_claimFrames.Clear();
			return paused;
		}

		/// <summary>Wrap a line in the game's autopause notice.</summary>
		public static string PausedLine(string text) => Paused(text);

		private static void News(EventScope e) {
			_claimFrames.Clear();
			_claimed.Clear();
			_fresh.Clear();
			_pausable = null;
			LastNewsFrame = -1;
			LastNewsAt = double.MinValue;
			HashSet<News> seen = null;
			e.On(GameMB.NewsService.News, list => {
				// The list as it is when the settlement loads is not news.
				if (seen == null) {
					seen = new HashSet<News>(list);
					return;
				}
				foreach (var news in list) {
					if (news == null || !seen.Add(news) || string.IsNullOrEmpty(news.content)) continue;
					// Asked now: on the next frame the lost villager is gone from the list.
					if (SaidByItsOwnEvent(news)) continue;
					int frame = Time.frameCount;
					var entry = new Fresh { News = news, Frame = frame, Text = news.content, Pause = IsPause(news) };
					// A frame some event has claimed: its news is part of that event's line.
					if (_claimFrames.Contains(frame)) {
						_claimed.Add(entry);
						continue;
					}
					if (entry.Pause) {
						// One moment, one line: the notice goes around the line that says the moment.
						if (_pausable != null && _pausableFrame == frame) {
							_pausable.Text = Paused(_pausable.Text);
							_pausable = null;
							continue;
						}
						var other = _fresh.LastOrDefault(fresh => fresh.Frame == frame && !fresh.Pause);
						if (other != null) {
							other.Text = Paused(other.Text);
							continue;
						}
					} else {
						var pause = _fresh.LastOrDefault(fresh => fresh.Frame == frame && fresh.Pause);
						if (pause != null) {
							_fresh.Remove(pause);
							entry.Text = Paused(entry.Text);
						}
						LastNewsFrame = frame;
						LastNewsAt = Time.unscaledTimeAsDouble;
					}
					// Spoken on the next frame, unless an event the game raises after it takes it.
					_fresh.Add(entry);
					Vector2Int? place = PlaceOf(news.broadcaster);
					e.Defer(() => {
						if (_fresh.Remove(entry)) e.Say(entry.Text, place, news.description);
					});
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

		/// <summary>The tile a click on a news item would focus, when it has one.</summary>
		public static Vector2Int? PlaceOf(IBroadcaster broadcaster) {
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
