using System;
using System.Collections.Generic;

namespace ATSAccessibility.Buffers {
	/// <summary>
	/// One review "buffer": a named, ordered list of text lines the player scrubs through with the
	/// buffer keys (see <see cref="BufferControls"/>). A buffer is separate from focus navigation: a
	/// parallel review channel onto a live thing (the event history, the focused building).
	/// Subclasses bind a live game object and override <see cref="Update"/>
	/// to repopulate from it, so a buffer always reads the current state when navigated.
	/// </summary>
	internal class Buffer {
		private readonly List<string> _contents = new List<string>();

		public string Key { get; }

		private bool _enabled;
		public bool Enabled {
			get => _enabled;
			set { _enabled = value; if (!value) ClearBinding(); }
		}

		public int Position { get; private set; }

		/// <summary>When true, switching to this buffer jumps to the latest (last) line — for an append-only
		/// stream like an event log.</summary>
		public bool FollowLatest { get; set; }

		/// <summary>The string-table key of the buffer's spoken name, in the owning area's table.</summary>
		public string LabelKey { get; }

		public Buffer(string key, string labelKey) { Key = key; LabelKey = labelKey; }

		/// <summary>The spoken buffer name.</summary>
		public string Label => Loc.T(LabelKey);

		public void Add(string item) { if (!string.IsNullOrEmpty(item)) _contents.Add(item); }
		public void Clear() { _contents.Clear(); Position = 0; }

		/// <summary>Drop the oldest line, for a stream that keeps only so many. The cursor stays on
		/// the line it was on (or on the new oldest, if it was on the one dropped).</summary>
		public void RemoveFirst() {
			if (_contents.Count == 0) return;
			_contents.RemoveAt(0);
			if (Position > 0) Position--;
		}
		public bool IsEmpty => _contents.Count == 0;
		public int Count => _contents.Count;

		public string CurrentItem {
			get {
				if (_contents.Count == 0) return null;
				if (Position >= _contents.Count) Position = 0;
				return _contents[Position];
			}
		}

		public virtual bool MoveToNext() {
			Update();
			if (Position + 1 >= _contents.Count) return false;
			Position++;
			return true;
		}

		public virtual bool MoveToPrevious() {
			Update();
			if (Position - 1 < 0) return false;
			Position--;
			return true;
		}

		public virtual bool MoveToPosition(int position) {
			if (position < 0 || position >= _contents.Count) return false;
			Position = position;
			return true;
		}

		/// <summary>Called when the buffer becomes active or is navigated — subclasses refresh their lines
		/// from the bound live object here.</summary>
		public virtual void Update() { }

		/// <summary>Called when the buffer is disabled — subclasses clear their bound object so stale data
		/// isn't shown if it's re-enabled.</summary>
		protected virtual void ClearBinding() { }

		/// <summary>Clear and repopulate while preserving the cursor position (so a live refresh during
		/// item navigation doesn't snap the user back to the top).</summary>
		protected void Repopulate(Action populate) {
			var saved = Position;
			Clear();
			populate();
			if (saved > 0 && saved < Count) MoveToPosition(saved);
		}
	}
}
