using Eremite.WorldMap;
using UnityEngine;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// Distance and direction on the world map's hexes, for the scanner.
	///
	/// INTERIM: the map core is getting one hex geometry for the whole mod (thread K3). Until it is
	/// on this branch, this class answers from the game's own cube and world-position helpers, and
	/// gives every direction as one distance and a compass point. When K3's API lands, every method
	/// here becomes a call into it and nothing else in the scanner changes.
	/// </summary>
	internal sealed class HexScanGeometry: IScanGeometry {
		private readonly ScanDirectionWords _words;

		public HexScanGeometry(ScanDirectionWords words) {
			_words = words;
		}

		public int Distance(ScanPos from, ScanPos to) => WorldScanner.Cube(from).CubicDistanceTo(WorldScanner.Cube(to));

		// Where the game draws the hexes, in hex widths.
		private static Vector2 Offset(ScanPos from, ScanPos to) {
			Vector3 a = WorldScanner.Cube(from).CubicToWorld(), b = WorldScanner.Cube(to).CubicToWorld();
			return new Vector2(b.x - a.x, b.y - a.y) / WorldMapUtils.HexSize;
		}

		public string DirectionString(ScanPos from, ScanPos to) => CompassString(from, to);

		public string CompassString(ScanPos from, ScanPos to) {
			if (from == to) return "";
			var offset = Offset(from, to);
			return _words.Step(Distance(from, to), ScanBearing.Point(offset.x, offset.y));
		}

		public bool InArc(ScanPos from, ScanPos to, ScanDirection direction) {
			var offset = Offset(from, to);
			return ScanBearing.InArc(offset.x, offset.y, direction);
		}

		public void Displacement(ScanPos from, ScanPos to, out double right, out double up) {
			var offset = Offset(from, to);
			right = offset.x;
			up = offset.y;
		}

		public string CoordinateString(ScanPos position) => "";

		public string DirectionName(ScanDirection direction) => _words.Name(direction);
	}
}
