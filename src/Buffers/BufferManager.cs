using System.Collections.Generic;

namespace ATSAccessibility.Buffers {
	/// <summary>
	/// The ring of <see cref="Buffer"/>s and the current position within it. Next and previous buffer
	/// cycle between enabled buffers (skipping disabled ones, wrapping); next and previous line move
	/// within the current buffer. Areas add their buffers at
	/// load; <see cref="Reset"/> empties the ring on module Dispose.
	/// </summary>
	internal sealed class BufferManager {
		public static BufferManager Instance { get; } = new BufferManager();

		private readonly List<Buffer> _buffers = new List<Buffer>();
		private int _position = -1;

		/// <summary>Add a buffer to the ring. A second buffer with the same key replaces nothing and is
		/// ignored (logged), so a double registration cannot show a buffer twice.</summary>
		public void Add(Buffer buffer) {
			if (buffer == null) return;
			if (GetBuffer(buffer.Key) != null) {
				Main.Log?.Error("BufferManager: buffer key added twice: " + buffer.Key);
				return;
			}
			_buffers.Add(buffer);
		}

		public Buffer GetBuffer(string key) {
			foreach (var b in _buffers) if (b.Key == key) return b;
			return null;
		}

		public Buffer CurrentBuffer {
			get {
				if (_position < 0 || _position >= _buffers.Count) return null;
				var b = _buffers[_position];
				return b.Enabled ? b : null;
			}
		}

		public void EnableBuffer(string key, bool enabled) {
			var b = GetBuffer(key);
			if (b == null) return;
			b.Enabled = enabled;
			if (!enabled && b == CurrentBuffer) MoveToPrevious();
			else if (enabled && _position == -1) { _position = _buffers.IndexOf(b); b.Update(); }
		}

		public void SetCurrentBuffer(string key) {
			for (int i = 0; i < _buffers.Count; i++)
				if (_buffers[i].Key == key) {
					_buffers[i].Update();
					if (_buffers[i].FollowLatest && _buffers[i].Count > 0)
						_buffers[i].MoveToPosition(_buffers[i].Count - 1);
					_position = i;
					return;
				}
		}

		public bool MoveToNext() => Step(+1);
		public bool MoveToPrevious() => Step(-1);

		// Walk the ring in the given direction to the next enabled buffer; refresh it and (if it follows
		// the latest) jump to its last line. Returns false when no enabled buffer exists.
		private bool Step(int dir) {
			if (_buffers.Count == 0) return false;
			int start = _position < 0 ? (dir > 0 ? _buffers.Count - 1 : 0) : _position;
			int i = start;
			do {
				i += dir;
				if (i >= _buffers.Count) i = 0;
				if (i < 0) i = _buffers.Count - 1;
				if (_buffers[i].Enabled) {
					_position = i;
					_buffers[i].Update();
					if (_buffers[i].FollowLatest && _buffers[i].Count > 0)
						_buffers[i].MoveToPosition(_buffers[i].Count - 1);
					return true;
				}
			} while (i != start);
			return false;
		}

		/// <summary>Empty the ring (module Dispose).</summary>
		public void Reset() {
			_buffers.Clear();
			_position = -1;
		}
	}
}
