using System;
using System.Collections.Generic;

namespace ATSAccessibility.Map {
	/// <summary>
	/// What Enter does on a place of a map (a tile, a hex): handlers tried in ascending order until
	/// one answers true. A handler that throws ends the chain and is logged.
	/// </summary>
	public sealed class MapActivators<T> where T : class {
		private sealed class Handler {
			public int Order;
			public Func<T, bool> Run;
		}

		private readonly List<Handler> _handlers = new List<Handler>();

		public void Add(int order, Func<T, bool> handler) {
			if (handler == null) throw new ArgumentNullException(nameof(handler));
			int at = _handlers.Count;
			while (at > 0 && _handlers[at - 1].Order > order) at--;
			_handlers.Insert(at, new Handler { Order = order, Run = handler });
		}

		public void Run(T place) {
			if (place == null) return;
			foreach (var handler in _handlers.ToArray()) {
				try {
					if (handler.Run(place)) return;
				} catch (Exception e) {
					Main.Log?.Error("[map] Enter handler threw: " + e);
					return;
				}
			}
		}

		internal void Clear() => _handlers.Clear();
	}
}
