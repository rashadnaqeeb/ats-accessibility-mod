using System;
using System.Collections.Generic;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>The words directions are spoken with, short ("3e") or long ("3 east"). Shared by
	/// both maps' geometries so a direction reads the same on each.</summary>
	public sealed class ScanDirectionWords {
		private readonly IScanText _text;
		private readonly Func<bool> _longForm;

		public ScanDirectionWords(IScanText text, Func<bool> longForm) {
			_text = text ?? throw new ArgumentNullException(nameof(text));
			_longForm = longForm ?? (() => false);
		}

		public bool Long => _longForm();

		/// <summary>A compass point: one of n, ne, e, se, s, sw, w, nw.</summary>
		public string Point(string point) {
			// The map core's words, shared with the world map's hex geometry.
			// loc-used: map.dir.*
			return _text.Text(Long ? "map.dir.long." + point : "map.dir." + point);
		}

		/// <summary>A count of steps one way: "3e", or "3 east".</summary>
		public string Step(int count, string point)
			=> _text.Text(Long ? "map.dir.step.long" : "map.dir.step", new { count, direction = Point(point) });

		public string Name(ScanDirection direction) {
			switch (direction) {
				case ScanDirection.North: return Point("n");
				case ScanDirection.East: return Point("e");
				case ScanDirection.South: return Point("s");
				default: return Point("w");
			}
		}
	}

	/// <summary>Angles shared by every geometry: the eight compass points and the four quarter
	/// circles the scanner can be limited to. Angles run counter-clockwise from east, as atan2 gives
	/// them for a screen where right is +x and up is +y.</summary>
	public static class ScanBearing {
		private static readonly string[] Points = { "e", "ne", "n", "nw", "w", "sw", "s", "se" };

		/// <summary>The angle of a screen-space offset, in [0, 2 pi).</summary>
		public static double Angle(double right, double up) {
			double angle = Math.Atan2(up, right);
			if (angle < 0) angle += 2 * Math.PI;
			return angle;
		}

		/// <summary>The nearest of the eight compass points to an offset.</summary>
		public static string Point(double right, double up) {
			const double slot = Math.PI / 4;
			int index = (int)Math.Floor(Angle(right, up) / slot + 0.5) % 8;
			return Points[index];
		}

		private static double Center(ScanDirection direction) {
			switch (direction) {
				case ScanDirection.East: return 0;
				case ScanDirection.North: return Math.PI / 2;
				case ScanDirection.West: return Math.PI;
				default: return 3 * Math.PI / 2;
			}
		}

		/// <summary>Whether an offset lies in the quarter circle around a direction. The four
		/// quarters cover the circle with no gap; an offset exactly on a diagonal belongs to both
		/// its neighbours. No offset at all is in every quarter.</summary>
		public static bool InArc(double right, double up, ScanDirection direction) {
			if (right == 0 && up == 0) return true;
			double difference = Math.Abs(Angle(right, up) - Center(direction));
			if (difference > Math.PI) difference = 2 * Math.PI - difference;
			return difference <= Math.PI / 4 + 1e-9;
		}
	}

	/// <summary>
	/// Distance and direction on the settlement's square grid. East is +x and north is +y, the way
	/// the tile cursor's arrows move. Distance is the number of cursor steps (the arrows move along
	/// the axes only).
	/// </summary>
	public sealed class SquareGeometry: IScanGeometry {
		private readonly ScanDirectionWords _words;
		private readonly Func<ScanPos, string> _coordinates;

		/// <param name="coordinates">The spoken coordinates of a tile, or null when there are none.</param>
		public SquareGeometry(ScanDirectionWords words, Func<ScanPos, string> coordinates = null) {
			_words = words ?? throw new ArgumentNullException(nameof(words));
			_coordinates = coordinates;
		}

		public int Distance(ScanPos from, ScanPos to) => Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y);

		public string DirectionString(ScanPos from, ScanPos to) {
			int dx = to.X - from.X, dy = to.Y - from.Y;
			var parts = new List<string>(2);
			if (dx != 0) parts.Add(_words.Step(Math.Abs(dx), dx > 0 ? "e" : "w"));
			if (dy != 0) parts.Add(_words.Step(Math.Abs(dy), dy > 0 ? "n" : "s"));
			return string.Join(", ", parts);
		}

		public string CompassString(ScanPos from, ScanPos to) {
			if (from == to) return "";
			return _words.Step(Distance(from, to), ScanBearing.Point(to.X - from.X, to.Y - from.Y));
		}

		public bool InArc(ScanPos from, ScanPos to, ScanDirection direction)
			=> ScanBearing.InArc(to.X - from.X, to.Y - from.Y, direction);

		public void Displacement(ScanPos from, ScanPos to, out double right, out double up) {
			right = to.X - from.X;
			up = to.Y - from.Y;
		}

		public string CoordinateString(ScanPos position) => _coordinates?.Invoke(position) ?? "";

		public string DirectionName(ScanDirection direction) => _words.Name(direction);
	}

	/// <summary>
	/// The direction beep's numbers, as in the Civ V mod: how far right sets the pan, how far up
	/// sets the pitch, distance sets the volume.
	/// </summary>
	public static class ScanBeepMath {
		/// <summary>Pan, pitch and volume for a target seen from an origin.</summary>
		/// <param name="right">Grid steps to the right (negative: left).</param>
		/// <param name="up">Grid steps up (negative: down).</param>
		/// <param name="distance">Cursor steps to the target.</param>
		/// <param name="panSteps">Steps to the side at which the pan is full.</param>
		/// <param name="stepsPerSemitone">Steps up for one semitone.</param>
		/// <param name="maxSemitones">The furthest the pitch moves either way.</param>
		/// <param name="range">The distance at which the beep has faded to nothing.</param>
		public static void Compute(double right, double up, int distance, double panSteps, double stepsPerSemitone,
			double maxSemitones, double range, out float pan, out float pitch, out float volume) {
			pan = (float)Clamp(panSteps > 0 ? right / panSteps : 0, -1, 1);
			double semitones = Clamp(stepsPerSemitone > 0 ? up / stepsPerSemitone : 0, -maxSemitones, maxSemitones);
			pitch = (float)Math.Pow(2, semitones / 12);
			volume = (float)Clamp(range > 0 ? 1 - distance / range : 1, 0, 1);
		}

		private static double Clamp(double value, double low, double high) => value < low ? low : value > high ? high : value;
	}
}
