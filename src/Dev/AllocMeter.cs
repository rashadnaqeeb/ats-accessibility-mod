#if DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace ATSAccessibility.Dev {
	/// <summary>
	/// Measures how much each stage of the module's tick allocates, against the whole frame. Mono's
	/// per-thread counter answers 0 here, so it reads the heap's used size before and after each
	/// stage: coarse (a few KB at a time), but fair over thousands of frames. A stage during which
	/// a collection ran is left out. Off until <see cref="Start"/>.
	/// </summary>
	public static class AllocMeter {
		private sealed class Row { public long Bytes; public double Ms; public int Frames; }

		public static bool On;
		private static readonly Dictionary<string, Row> _rows = new Dictionary<string, Row>();
		private static readonly Stopwatch _watch = new Stopwatch();
		private static long _frameStartMem = -1, _frameBytes;
		private static int _frameStartGc, _frames, _framesMeasured, _collections, _startGc;

		public static void Start() {
			_rows.Clear();
			_frameStartMem = -1;
			_frameBytes = 0;
			_frames = _framesMeasured = 0;
			_startGc = GC.CollectionCount(0);
			On = true;
		}

		public static void Stop() => On = false;

		internal static void Stage(string what, Action run) {
			int gc = GC.CollectionCount(0);
			long before = GC.GetTotalMemory(false);
			_watch.Restart();
			try {
				run();
			} finally {
				_watch.Stop();
				long after = GC.GetTotalMemory(false);
				if (!_rows.TryGetValue(what, out Row row)) _rows[what] = row = new Row();
				row.Ms += _watch.Elapsed.TotalMilliseconds;
				row.Frames++;
				if (GC.CollectionCount(0) == gc && after > before) row.Bytes += after - before;
			}
		}

		/// <summary>Called first in each tick: the whole last frame, the game's work and the mod's.</summary>
		internal static void Frame() {
			long now = GC.GetTotalMemory(false);
			int gc = GC.CollectionCount(0);
			if (_frameStartMem >= 0) {
				_frames++;
				if (gc == _frameStartGc && now >= _frameStartMem) { _frameBytes += now - _frameStartMem; _framesMeasured++; }
			}
			_frameStartMem = now;
			_frameStartGc = gc;
		}

		public static string Report() {
			var b = new StringBuilder();
			double perFrame = _framesMeasured > 0 ? (double)_frameBytes / _framesMeasured : 0;
			long mod = _rows.Values.Sum(r => r.Bytes);
			int ticks = _rows.Values.Select(r => r.Frames).DefaultIfEmpty(0).Max();
			b.AppendFormat("frames {0}, measured {1}, collections {2}, whole frame {3:0} KB in all ({4:0} bytes per frame), mod {5:0} KB in all\n",
				_frames, _framesMeasured, GC.CollectionCount(0) - _startGc, _frameBytes / 1024.0, perFrame, mod / 1024.0);
			foreach (var kv in _rows.OrderByDescending(kv => kv.Value.Bytes))
				b.AppendFormat("{0}: {1:0} KB in all, {2:0} bytes per frame, {3:0.000} ms per frame\n",
					kv.Key, kv.Value.Bytes / 1024.0, (double)kv.Value.Bytes / kv.Value.Frames, kv.Value.Ms / kv.Value.Frames);
			return b.ToString();
		}
	}
}
#endif
