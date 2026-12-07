using System;
using System.Collections.Generic;

namespace ATSAccessibility.Map {
	/// <summary>Where a readout piece speaks.</summary>
	public enum PieceVisibility {
		/// <summary>Only where the player can see the map (the default).</summary>
		Revealed,
		/// <summary>Only under fog: an unrevealed glade, an unexplored hex.</summary>
		Hidden,
		/// <summary>Everywhere.</summary>
		Both,
	}

	/// <summary>
	/// An ordered list of readout pieces over one kind of place (a settlement tile, a world map
	/// hex). Each piece answers one short phrase in the player's language, or nothing; the phrases
	/// are joined with commas. A piece that throws loses its own phrase and is logged once.
	/// </summary>
	public sealed class ReadoutPieces<T> where T : class {
		private sealed class Piece {
			public string Key;
			public int Order;
			public Func<T, string> Text;
			public PieceVisibility Visibility;
			public bool Transient;
		}

		private readonly string _what;
		private readonly Func<T, bool> _hidden;
		private readonly List<Piece> _pieces = new List<Piece>();
		private readonly HashSet<string> _logged = new HashSet<string>();

		/// <param name="what">Names the readout in the log ("tile", "hex").</param>
		/// <param name="hidden">Whether a place is under fog.</param>
		public ReadoutPieces(string what, Func<T, bool> hidden) {
			_what = what;
			_hidden = hidden;
		}

		/// <summary>Register a piece. Pieces speak in ascending <paramref name="order"/>; equal
		/// orders keep registration order. <paramref name="transient"/> marks a piece that changes
		/// without the place changing (villagers walking by, the coordinates): comparisons between
		/// places leave those out. A key registered twice throws, so it fails the load visibly.</summary>
		public void Add(string key, int order, Func<T, string> text,
			PieceVisibility visibility = PieceVisibility.Revealed, bool transient = false) {
			if (text == null) throw new ArgumentNullException(nameof(text));
			foreach (var p in _pieces)
				if (p.Key == key) throw new InvalidOperationException(_what + " readout piece registered twice: " + key);
			int at = _pieces.Count;
			while (at > 0 && _pieces[at - 1].Order > order) at--;
			_pieces.Insert(at, new Piece { Key = key, Order = order, Text = text, Visibility = visibility, Transient = transient });
		}

		/// <summary>The readout of a place, or null for none.</summary>
		public string Describe(T place, bool includeTransient = true) {
			if (place == null) return null;
			bool hidden = _hidden(place);
			var parts = new List<string>();
			foreach (var piece in _pieces) {
				if (piece.Transient && !includeTransient) continue;
				if (piece.Visibility == PieceVisibility.Revealed && hidden) continue;
				if (piece.Visibility == PieceVisibility.Hidden && !hidden) continue;
				string text;
				try {
					text = piece.Text(place);
				} catch (Exception e) {
					if (_logged.Add(piece.Key + "|" + e.GetType().Name + "|" + e.Message))
						Main.Log?.Error("[map] " + _what + " readout piece '" + piece.Key + "' threw: " + e);
					continue;
				}
				if (!string.IsNullOrEmpty(text)) parts.Add(text);
			}
			return string.Join(", ", parts);
		}

		internal void Clear() {
			_pieces.Clear();
			_logged.Clear();
		}
	}
}
