using System.Collections.Generic;
using ATSAccessibility.Buffers;
using ATSAccessibility.Events.Core;

namespace ATSAccessibility.Events {
	/// <summary>
	/// The history of spoken events, as a review buffer: one line per event, oldest first, each
	/// with the place it happened at when it has one. It keeps the last <see cref="Capacity"/>.
	///
	/// The cursor follows the newest line until the player steps back. After new events, the first
	/// step back reads the newest of them, the next one the event before it. A player reading older
	/// lines is not moved when new ones arrive; stepping forward to the end follows again.
	/// </summary>
	internal sealed class EventHistoryBuffer: Buffer {
		public const string BufferKey = "events";
		public const int Capacity = 200;

		private readonly List<EventPlace?> _places = new List<EventPlace?>();
		// The cursor is on the newest line and has not read it yet.
		private bool _unread;
		private bool _following = true;

		public EventHistoryBuffer() : base(BufferKey, "events.history") {
			FollowLatest = true;
		}

		/// <summary>Where a jump goes. Before the player has read anything of the newest events,
		/// the newest line that has a place; on a line the player chose, that line's place.</summary>
		public EventPlace? JumpPlace {
			get {
				if (!_unread) return CurrentPlace;
				for (int i = _places.Count - 1; i >= 0; i--)
					if (_places[i] != null) return _places[i];
				return null;
			}
		}

		/// <summary>The place of the line the cursor is on, if it has one.</summary>
		public EventPlace? CurrentPlace => IsEmpty || Position >= _places.Count ? null : _places[Position];

		public void Append(string text, EventPlace? place) {
			if (string.IsNullOrEmpty(text)) return;
			Add(text);
			_places.Add(place);
			if (Count > Capacity) {
				RemoveFirst();
				_places.RemoveAt(0);
			}
			if (_following) {
				MoveToPosition(Count - 1);
				_unread = true;
			}
		}

		public void Reset() {
			Clear();
			_places.Clear();
			_unread = false;
			_following = true;
		}

		// Switching to this buffer lands on the newest line and reads it: from there the cursor
		// follows again, and that line counts as read.
		public override bool MoveToPosition(int position) {
			bool moved = base.MoveToPosition(position);
			if (moved) {
				_unread = false;
				_following = Position >= Count - 1;
			}
			return moved;
		}

		public override bool MoveToPrevious() {
			if (_unread) {
				_unread = false; // the cursor is already on the newest line: read that one
				return true;
			}
			bool moved = base.MoveToPrevious();
			_following = Position >= Count - 1;
			return moved;
		}

		public override bool MoveToNext() {
			_unread = false;
			bool moved = base.MoveToNext();
			_following = Position >= Count - 1;
			return moved;
		}
	}
}
