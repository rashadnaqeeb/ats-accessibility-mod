#if DEBUG
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace ATSAccessibility.Dev {
	/// <summary>
	/// Thread-safe ring of text lines, each with a stable index that only grows. Readers poll with
	/// a cursor and get only what is new; <see cref="WaitFor"/> blocks until a line arrives. Used
	/// for the spoken-line tap and for the log.
	/// </summary>
	internal sealed class LineRing {
		private readonly int _capacity;
		private readonly object _lock = new object();
		private readonly List<string> _lines = new List<string>();
		private long _base; // index of _lines[0]

		public LineRing(int capacity) { _capacity = capacity; }

		public long Next { get { lock (_lock) return _base + _lines.Count; } }

		public void Add(string text) {
			if (string.IsNullOrEmpty(text)) return;
			lock (_lock) {
				_lines.Add(text);
				if (_lines.Count > _capacity) { _lines.RemoveAt(0); _base++; }
				Monitor.PulseAll(_lock);
			}
		}

		/// <summary>Block until a line with index at or after <paramref name="since"/> exists, or the
		/// time runs out.</summary>
		public void WaitFor(long since, int milliseconds) {
			var deadline = System.Diagnostics.Stopwatch.StartNew();
			lock (_lock) {
				while (_base + _lines.Count <= since) {
					int left = milliseconds - (int)deadline.ElapsedMilliseconds;
					if (left <= 0) return;
					Monitor.Wait(_lock, left);
				}
			}
		}

		/// <summary>Lines from <paramref name="since"/> on, one per line as "index: text".</summary>
		public string Render(long since, out long next, string grep = null) {
			lock (_lock) {
				long end = _base + _lines.Count;
				if (since < _base) since = _base;
				var sb = new StringBuilder();
				for (long i = since; i < end; i++) {
					string line = _lines[(int)(i - _base)];
					if (grep != null && line.IndexOf(grep, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
					sb.Append(i).Append(": ").Append(line).Append('\n');
				}
				next = end;
				return sb.ToString();
			}
		}
	}
}
#endif
