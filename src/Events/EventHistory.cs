using System.Collections.Generic;
using ATSAccessibility.Events.Core;

namespace ATSAccessibility.Events {
	/// <summary>
	/// The history of spoken events: one line per event, oldest first, each with the place it
	/// happened at when it has one. It keeps the last <see cref="Capacity"/>.
	///
	/// The player starts at the newest line: the first step, either way, reads it, the next step
	/// back the event before it. The line they stepped to stays theirs until a new event comes,
	/// which puts them back at the newest.
	/// </summary>
	internal sealed class EventHistory {
		public const int Capacity = 200;

		private readonly List<(string text, EventPlace? place)> _lines = new List<(string, EventPlace?)>();
		private int _position;

		// The player has stepped to a line since the last event.
		private bool _stepped;

		public int Count => _lines.Count;

		/// <summary>The line the player is on, or null when there is none.</summary>
		public string Current => _lines.Count == 0 ? null : _lines[_position].text;

		/// <summary>Where a jump goes: the place of the line stepped to, else the newest line that
		/// has a place.</summary>
		public EventPlace? JumpPlace {
			get {
				if (_stepped) return _lines[_position].place;
				for (int i = _lines.Count - 1; i >= 0; i--)
					if (_lines[i].place != null) return _lines[i].place;
				return null;
			}
		}

		public void Append(string text, EventPlace? place) {
			if (string.IsNullOrEmpty(text)) return;
			_lines.Add((text, place));
			if (_lines.Count > Capacity) _lines.RemoveAt(0);
			_position = _lines.Count - 1;
			_stepped = false;
		}

		/// <summary>One line back (-1) or on (1). At either end the player stays where they are.</summary>
		public void Step(int by) {
			if (_lines.Count == 0) return;
			int to = _position + by;
			if (_stepped && to >= 0 && to < _lines.Count) _position = to;
			_stepped = true;
		}

		public void Reset() {
			_lines.Clear();
			_position = 0;
			_stepped = false;
		}
	}
}
