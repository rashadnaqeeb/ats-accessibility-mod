using System;
using System.Collections.Generic;
using ATSAccessibility.Events.Core;
using ATSAccessibility.Map;
using ATSAccessibility.Settings;
using Eremite.Controller;
using UnityEngine;

namespace ATSAccessibility.Events {
	/// <summary>
	/// The one dispatcher of game events. An event is one registration: its name and settings
	/// group, and a hook that subscribes to the game and says what happened (see
	/// <c>docs/events.md</c>). Registering it adds its switch to the settings tree.
	///
	/// Hooks run each time a settlement (or the world map) has finished loading, on that visit's
	/// own services, and everything they subscribed is disposed when the visit ends or the module
	/// unloads. So nothing is announced while a save is being restored, and a hot reload doubles
	/// nothing.
	///
	/// Lines go through <see cref="EventPipeline"/> (batching, collapsing, order), are spoken
	/// queued, never interrupting, and are kept in the history buffer.
	/// </summary>
	internal static class GameEvents {
		/// <summary>How long after a visit starts events stay silent: the game fires a burst of its
		/// own while a settlement settles in (the first season, the starting villagers).</summary>
		public const double StartGraceSeconds = 2;

		private sealed class Registration {
			public EventDef Def;
			public Action<EventScope> Hook;
			public bool Settlement;
		}

		private static readonly List<Registration> _registrations = new List<Registration>();
		private static readonly Dictionary<EventDef, BoolSetting> _switches = new Dictionary<EventDef, BoolSetting>();
		private static EventPipeline _pipeline;
		private static EventSession _settlement;
		private static EventSession _world;
		private static double _hushedUntil;

		/// <summary>The history of spoken events. Null until <see cref="Start"/>.</summary>
		public static EventHistoryBuffer History { get; private set; }

		/// <summary>Register an event of the settlement. Call from an area's RegisterSettings.
		/// <paramref name="hook"/> runs every time a settlement has loaded.</summary>
		public static EventDef Settlement(string key, string group, string labelKey, Action<EventScope> hook,
			bool on = true, int priority = 0, double repeatSeconds = 0)
			=> Register(key, group, labelKey, hook, on, priority, repeatSeconds, settlement: true);

		/// <summary>Register an event of the world map. <paramref name="hook"/> runs every time the
		/// world map has loaded.</summary>
		public static EventDef WorldMap(string key, string group, string labelKey, Action<EventScope> hook,
			bool on = true, int priority = 0, double repeatSeconds = 0)
			=> Register(key, group, labelKey, hook, on, priority, repeatSeconds, settlement: false);

		private static EventDef Register(string key, string group, string labelKey, Action<EventScope> hook,
			bool on, int priority, double repeatSeconds, bool settlement) {
			if (hook == null) throw new ArgumentNullException(nameof(hook));
			var def = new EventDef(key, group, labelKey, on, priority, repeatSeconds);
			_switches[def] = EventSettings.Add(def);
			_registrations.Add(new Registration { Def = def, Hook = hook, Settlement = settlement });
			return def;
		}

		/// <summary>Whether the player has this event switched on.</summary>
		public static bool Enabled(EventDef def)
			=> def != null && (!_switches.TryGetValue(def, out var setting) || setting.Value);

		/// <summary>After the settings have loaded: the pipeline and the history.</summary>
		public static void Start() {
			History = new EventHistoryBuffer();
			_pipeline = new EventPipeline {
				Enabled = Enabled,
				Repeated = (text, count) => Localization.Plurals.Text("events.repeated", count, new { text, count }),
				Speak = text => Tts.Speak(text), // queued: an event never cuts off what is being said
				Record = (text, place) => History.Append(TextUtil.StripRichText(text), place),
			};
		}

		private static bool _ticked;

		/// <summary>Every frame: follow the game in and out of settlements and the world map, run
		/// the hooks' polls, speak what is due.</summary>
		public static void Tick() {
			if (_pipeline == null) return;
			double now = Time.unscaledTimeAsDouble;
			bool first = !_ticked;
			_ticked = true;
			Follow(ref _settlement, SettlementMap.Loaded ? GameController.Instance.GameServices : null, settlement: true, now);
			if (first && _settlement != null) _settlement.Resumed = true;
			Follow(ref _world, HexMap.Loaded ? WorldController.Instance.WorldServices : null, settlement: false, now);
			_settlement?.Run(now);
			_world?.Run(now);
			_pipeline.Tick(now);
		}

		// One session per visit: the game builds new services for every settlement and every
		// return to the world map, and never completes the old ones' subjects.
		private static void Follow(ref EventSession session, object services, bool settlement, double now) {
			if (ReferenceEquals(session?.Owner, services)) return;
			if (session != null) {
				session.Dispose();
				session = null;
				_pipeline.Clear();
			}
			// Places belong to one settlement: the history starts over with each.
			if (settlement) History.Reset();
			if (services == null) return;
			session = new EventSession(services, settlement, now);
			foreach (var registration in _registrations) {
				if (registration.Settlement != settlement) continue;
				try {
					registration.Hook(new EventScope(registration.Def, session));
				} catch (Exception e) {
					Main.Log?.Error("[events] " + registration.Def.Key + " could not hook the game: " + e);
				}
			}
		}

		/// <summary>Hand a line to the pipeline. Hooks speak through their <see cref="EventScope"/>.</summary>
		internal static bool Raise(EventLine line) {
			if (_pipeline == null) return false;
			double now = Time.unscaledTimeAsDouble;
			if (now < _hushedUntil) return false;
			return _pipeline.Raise(line, now);
		}

		/// <summary>Drop the lines that are waiting to be spoken and stay silent for a moment: a
		/// screen is about to say what they lead up to.</summary>
		public static void Hush(double seconds) {
			_pipeline?.DropPending();
			_hushedUntil = Time.unscaledTimeAsDouble + seconds;
		}

		/// <summary>Undo everything (module Dispose).</summary>
		public static void Dispose() {
			_settlement?.Dispose();
			_world?.Dispose();
			_settlement = null;
			_world = null;
			_registrations.Clear();
			_switches.Clear();
			EventSession.Forget();
			_pipeline = null;
			_ticked = false;
			_hushedUntil = 0;
			History = null;
		}
	}

	/// <summary>One visit to a settlement or to the world map: what the hooks subscribed and
	/// poll, disposed together when the visit ends.</summary>
	internal sealed class EventSession: IDisposable {
		private sealed class Poll {
			public double Every;
			public double Next;
			public Action Run;
			public string Owner;
		}

		private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
		private readonly List<Poll> _polls = new List<Poll>();
		private readonly List<KeyValuePair<string, Action>> _deferred = new List<KeyValuePair<string, Action>>();

		/// <summary>The game's services object of this visit: a new one means a new visit.</summary>
		public object Owner { get; }
		public bool Settlement { get; }
		public double StartedAt { get; }
		public bool Disposed { get; private set; }

		/// <summary>The mod was loaded anew while the player was in this settlement: what was already so
		/// has been said.</summary>
		public bool Resumed { get; set; }

		public EventSession(object owner, bool settlement, double now) {
			Owner = owner;
			Settlement = settlement;
			StartedAt = now;
		}

		public void Add(IDisposable subscription) {
			if (subscription != null) _subscriptions.Add(subscription);
		}

		public void AddPoll(string owner, double seconds, Action run)
			=> _polls.Add(new Poll { Owner = owner, Every = seconds, Next = StartedAt + seconds, Run = run });

		public void Defer(string owner, Action run) => _deferred.Add(new KeyValuePair<string, Action>(owner, run));

		public void Run(double now) {
			if (_deferred.Count > 0) {
				var due = _deferred.ToArray();
				_deferred.Clear();
				foreach (var pair in due) Guard(pair.Key, pair.Value);
			}
			foreach (var poll in _polls) {
				if (now < poll.Next) continue;
				poll.Next = now + poll.Every;
				Guard(poll.Owner, poll.Run);
			}
		}

		// One event that throws must not take the others with it. The same failure is logged once.
		private static readonly HashSet<string> _reported = new HashSet<string>();

		/// <summary>Start logging failures afresh (module Dispose).</summary>
		public static void Forget() => _reported.Clear();

		public static void Guard(string owner, Action run) {
			try {
				run();
			} catch (Exception e) {
				if (_reported.Add(owner + ": " + e.GetType().Name + ": " + e.Message))
					Main.Log?.Error("[events] " + owner + ": " + e);
			}
		}

		public void Dispose() {
			Disposed = true;
			foreach (var subscription in _subscriptions) {
				try { subscription.Dispose(); } catch (Exception e) { Main.Log?.Error("[events] unsubscribe: " + e.Message); }
			}
			_subscriptions.Clear();
			_polls.Clear();
			_deferred.Clear();
		}
	}

	/// <summary>
	/// What an event's hook works with: subscribe to the game, and say what happened. Bound to one
	/// event and one visit.
	/// </summary>
	internal sealed class EventScope {
		private readonly EventSession _session;

		public EventDef Event { get; }

		public EventScope(EventDef def, EventSession session) {
			Event = def;
			_session = session;
		}

		/// <summary>True while the visit is still settling in. <see cref="Say"/> is silent then.</summary>
		public bool Starting => Time.unscaledTimeAsDouble - _session.StartedAt < GameEvents.StartGraceSeconds;

		/// <summary>True while nothing may be announced at all: the game is building an adopted
		/// town under its loading screen.</summary>
		public bool Quiet => _session.Settlement && SettlementQuiet();

		/// <summary>See <see cref="EventSession.Resumed"/>. Known from the first poll on.</summary>
		public bool Resumed => _session.Resumed;

		/// <summary>Seconds since the visit started.</summary>
		public double Age => Time.unscaledTimeAsDouble - _session.StartedAt;

		/// <summary>Whether the player has this event switched on. <see cref="Say"/> checks it;
		/// ask only to skip work.</summary>
		public bool Enabled => GameEvents.Enabled(Event);

		/// <summary>Subscribe to one of the game's observables for this visit.</summary>
		public void On<T>(IObservable<T> source, Action<T> handler) {
			if (source == null) throw new ArgumentNullException(nameof(source));
			string owner = Event.Key;
			_session.Add(UniRx.ObservableExtensions.Subscribe(source, value => {
				if (_session.Disposed) return;
				EventSession.Guard(owner, () => handler(value));
			}));
		}

		/// <summary>Look at the game every so many seconds, for what it has no observable for.</summary>
		public void Every(double seconds, Action poll) => _session.AddPoll(Event.Key, seconds, poll);

		/// <summary>Run once on the next frame: after the game has finished what it was doing when
		/// it raised the event.</summary>
		public void Defer(Action action) => _session.Defer(Event.Key, action);

		/// <summary>Announce: queued speech and a history line. <paramref name="text"/> is already
		/// localized. <paramref name="place"/> is the tile the history can jump to.
		/// <paramref name="detail"/> is kept in the history only. Answers the line as it now waits to
		/// be spoken, or null when it was dropped.</summary>
		public EventLine Say(string text, Vector2Int? place = null, string detail = null)
			=> Raise(Event, text, place, detail, silent: false, unrecorded: false);

		/// <summary>Keep a line in the history without speaking it.</summary>
		public EventLine Keep(string text, Vector2Int? place = null, string detail = null)
			=> Raise(Event, text, place, detail, silent: true, unrecorded: false);

		/// <summary>Speak a line without keeping it (a summary of lines kept one by one).</summary>
		public EventLine SayUnkept(string text)
			=> Raise(Event, text, null, null, silent: false, unrecorded: true);

		/// <summary>Announce under another event's switch: for a source that carries several
		/// events (the game's alert list).</summary>
		public EventLine SayAs(EventDef def, string text, Vector2Int? place = null, string detail = null)
			=> Raise(def, text, place, detail, silent: false, unrecorded: false);

		private EventLine Raise(EventDef def, string text, Vector2Int? place, string detail, bool silent, bool unrecorded) {
			if (_session.Disposed || string.IsNullOrEmpty(text)) return null;
			if (Starting) return null;
			if (Quiet) return null;
			var line = new EventLine(def, text) {
				Detail = detail,
				Place = place == null ? (EventPlace?)null : new EventPlace(place.Value.x, place.Value.y),
				Silent = silent,
				Unrecorded = unrecorded,
			};
			return GameEvents.Raise(line) ? line : null;
		}

		// While the game builds an adopted town under its loading screen it places buildings,
		// villagers and orders by the dozen. The game's own autopause news stays silent then too.
		private static bool SettlementQuiet() {
			try {
				return Eremite.GameMB.GameBlackboardService.LateTownGenerationActive.Value;
			} catch (Exception) {
				return false; // the settlement is going away
			}
		}
	}
}
