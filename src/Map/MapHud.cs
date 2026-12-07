using System;
using System.Collections.Generic;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Map {
	/// <summary>
	/// The Tab stops of a map screen's HUD. The map has the keyboard by default; Tab enters the first
	/// stop, Tab past the last one or Escape returns to the map (the navigator and the map screen do
	/// that part). A thread that owns a stop registers it here once, at load, and declares its
	/// controls fresh from the live game on every render, like any screen's Build.
	///
	/// A stop that declares no controls this render is simply absent, so "Waiting for you" can
	/// vanish while it is empty.
	/// </summary>
	public sealed class MapHud {
		private sealed class Stop {
			public string Key;
			public int Order;
			public Action<GraphBuilder> Build;
			public float BrokenUntil; // a stop whose build threw sits out until then
		}

		// How long a stop that threw is left out before it is tried again.
		private const float RetryAfter = 2f;

		private readonly List<Stop> _stops = new List<Stop>();

		/// <summary>How many stops are registered.</summary>
		public int Count => _stops.Count;

		/// <summary>Register a stop. <paramref name="key"/> names the Tab stop (it keys the remembered
		/// position, so keep it stable). Stops are built in ascending <paramref name="order"/>; equal
		/// orders keep registration order. <paramref name="build"/> runs inside its own
		/// <see cref="GraphBuilder.BeginStop"/>: add items, contexts and groups, and leave every
		/// context and row you open closed. A key registered twice throws, so it fails the load visibly.</summary>
		public void Add(string key, int order, Action<GraphBuilder> build) {
			if (string.IsNullOrEmpty(key)) throw new ArgumentException("a HUD stop needs a key", nameof(key));
			if (build == null) throw new ArgumentNullException(nameof(build));
			foreach (var s in _stops)
				if (s.Key == key) throw new InvalidOperationException("HUD stop registered twice: " + key);
			int at = _stops.Count;
			while (at > 0 && _stops[at - 1].Order > order) at--;
			_stops.Insert(at, new Stop { Key = key, Order = order, Build = build });
		}

		/// <summary>Declare every stop, in order. Called from the map screen's Build.
		///
		/// A stop whose build throws cannot be cut out of a half-built graph, so that one render is
		/// lost (the navigator logs it). The stop then sits out for a moment, so the other stops
		/// keep working, and is tried again.</summary>
		public void Build(GraphBuilder b) {
			float now = UnityEngine.Time.unscaledTime;
			foreach (var s in _stops) {
				if (now < s.BrokenUntil) continue;
				b.BeginStop(s.Key);
				try {
					s.Build(b);
				} catch (Exception e) {
					s.BrokenUntil = now + RetryAfter;
					throw new InvalidOperationException("HUD stop '" + s.Key + "' threw; it sits out for a moment", e);
				}
			}
		}

		internal void Clear() => _stops.Clear();
	}
}
