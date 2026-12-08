using System.Collections.Generic;
using ATSAccessibility.Buffers;
using ATSAccessibility.Events.Core;

namespace ATSAccessibility.Events {
	/// <summary>
	/// The history of spoken events, as a review buffer: one line per event, oldest first, each
	/// with the place it happened at when it has one. It keeps the last <see cref="Capacity"/>.
	///
	/// The player always starts at the newest line: the first step, either way, reads it, the next
	/// step back the event before it. While they keep stepping the cursor stays on their line,
	/// whatever arrives. Any other key of theirs ends that (<see cref="EndStepping"/>).
	/// </summary>
	internal sealed class EventHistoryBuffer: Buffer {
		public const string BufferKey = "events";
		public const int Capacity = 200;

		private readonly List<EventPlace?> _places = new List<EventPlace?>();

		/// <summary>The player is stepping through the lines now. Otherwise the cursor is on the
		/// newest line, which the first step reads.</summary>
		public bool Stepping { get; private set; }

		public EventHistoryBuffer() : base(BufferKey, "events.history") {
			FollowLatest = true;
		}

		/// <summary>Where a jump goes. While the player is stepping, the place of their line;
		/// otherwise the newest line that has a place.</summary>
		public EventPlace? JumpPlace {
			get {
				if (Stepping) return CurrentPlace;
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
			if (!Stepping) base.MoveToPosition(Count - 1);
		}

		/// <summary>The player pressed some other key: the next step starts from the newest line.</summary>
		public void EndStepping() {
			Stepping = false;
			base.MoveToPosition(Count - 1);
		}

		public void Reset() {
			Clear();
			_places.Clear();
			Stepping = false;
		}

		// Switching to this buffer lands on the newest line and reads it, so that is a step.
		public override bool MoveToPosition(int position) {
			bool moved = base.MoveToPosition(position);
			if (moved) Stepping = true;
			return moved;
		}

		public override bool MoveToPrevious() => Begin() || base.MoveToPrevious();

		public override bool MoveToNext() => Begin() || base.MoveToNext();

		// The first step: the cursor is already on the newest line, which is read.
		private bool Begin() {
			if (Stepping || IsEmpty) return false;
			Stepping = true;
			return true;
		}
	}
}
