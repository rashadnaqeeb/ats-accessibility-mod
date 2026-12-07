#if DEBUG
using System.Text;
using System.Threading;

namespace ATSAccessibility.Dev {
	/// <summary>
	/// Thread-safe ring of text lines, each with a stable index that only grows. Readers poll with
	/// a cursor and get only what is new; <see cref="WaitFor"/> blocks until a line arrives. Used
	/// for the spoken-line tap and for the log. Fixed size: adding a line never allocates beyond
	/// the line itself and never moves the others, however long the session.
	/// </summary>
	internal sealed class LineRing {
		private readonly object _lock = new object();
		private readonly string[] _lines;
		private long _next; // index the next line will get; lines [_next - count, _next) are held
		private int _count;

		public LineRing(int capacity) { _lines = new string[capacity]; }

		public long Next { get { lock (_lock) return _next; } }

		public void Add(string text) {
			if (string.IsNullOrEmpty(text)) return;
			lock (_lock) {
				_lines[(int)(_next % _lines.Length)] = text;
				_next++;
				if (_count < _lines.Length) _count++;
				Monitor.PulseAll(_lock);
			}
		}

		/// <summary>Block until a line with index at or after <paramref name="since"/> exists, or the
		/// time runs out.</summary>
		public void WaitFor(long since, int milliseconds) {
			var deadline = System.Diagnostics.Stopwatch.StartNew();
			lock (_lock) {
				while (_next <= since) {
					int left = milliseconds - (int)deadline.ElapsedMilliseconds;
					if (left <= 0) return;
					Monitor.Wait(_lock, left);
				}
			}
		}

		/// <summary>Lines from <paramref name="since"/> on, one per line as "index: text".</summary>
		public string Render(long since, out long next, string grep = null) {
			lock (_lock) {
				long first = _next - _count;
				if (since < first) since = first;
				var sb = new StringBuilder();
				for (long i = since; i < _next; i++) {
					string line = _lines[(int)(i % _lines.Length)];
					if (grep != null && line.IndexOf(grep, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
					sb.Append(i).Append(": ").Append(line).Append('\n');
				}
				next = _next;
				return sb.ToString();
			}
		}
	}
}
#endif
