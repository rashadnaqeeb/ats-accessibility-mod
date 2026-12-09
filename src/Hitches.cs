using System;
using System.Diagnostics;
using ATSAccessibility.Screens;

namespace ATSAccessibility {
	/// <summary>
	/// Logs frames that took long, so a player's report of lag can be told apart: a garbage
	/// collection, the mod's own work, or the game's. Each frame the module's tick is timed; when
	/// a frame took over <see cref="Threshold"/> seconds, the next frame notes it. Notes are
	/// gathered and written as one line at most every few seconds: the worst frame, how many
	/// there were, how many had a collection, the most the mod took in one of them, and the
	/// screen. Loading screens make long frames too; those are just counted with the rest.
	/// </summary>
	internal static class Hitches {
		private const float Threshold = 0.03f;   // seconds; a frame at 60 a second is 0.017
		private const float WriteEvery = 5f;     // seconds between lines
		private const int MaxLines = 300;        // per session: never a log that grows all night

		private static readonly Stopwatch _tick = new Stopwatch();
		private static double _lastTickMs;
		private static int _lastCollections = -1;

		private static int _count, _withCollection, _lines;
		private static float _worst, _writeAt;
		private static double _worstTickMs;
		private static string _screen;

		/// <summary>First in the module's tick.</summary>
		public static void FrameStart() {
			int collections = GC.CollectionCount(0);
			float frame = UnityEngine.Time.unscaledDeltaTime;
			bool collected = _lastCollections >= 0 && collections != _lastCollections;
			_lastCollections = collections;
			if (frame > Threshold && _lines < MaxLines) {
				_count++;
				if (collected) _withCollection++;
				if (frame > _worst) {
					_worst = frame;
					_screen = ScreenManager.Current?.Key;
				}
				if (_lastTickMs > _worstTickMs) _worstTickMs = _lastTickMs;
			}
			float now = UnityEngine.Time.unscaledTime;
			if (_count > 0 && now >= _writeAt) {
				_lines++;
				Main.Log?.Log(string.Format("[hitch] worst {0:0} ms, {1} frame(s) over {2:0} ms, {3} with a garbage collection, the mod took up to {4:0.0} ms, screen {5}",
					_worst * 1000f, _count, Threshold * 1000f, _withCollection, _worstTickMs, _screen ?? "none"));
				_count = _withCollection = 0;
				_worst = 0f;
				_worstTickMs = 0;
				_screen = null;
				_writeAt = now + WriteEvery;
			}
			_tick.Restart();
		}

		/// <summary>Last in the module's tick.</summary>
		public static void FrameEnd() {
			_tick.Stop();
			_lastTickMs = _tick.Elapsed.TotalMilliseconds;
		}
	}
}
