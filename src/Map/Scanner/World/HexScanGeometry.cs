using UnityEngine;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// The scanner's view of the world map's geometry. It has none of its own: every answer is the
	/// map core's <see cref="HexGeometry"/>, the one hex geometry of the mod.
	/// </summary>
	internal sealed class HexScanGeometry: IScanGeometry {
		private static Vector3Int Cube(ScanPos position) => WorldScanner.Cube(position);

		public int Distance(ScanPos from, ScanPos to) => HexGeometry.Distance(Cube(from), Cube(to));

		public string DirectionString(ScanPos from, ScanPos to) => HexGeometry.Path(Cube(from), Cube(to));

		public string CompassString(ScanPos from, ScanPos to) => HexGeometry.Bearing(Cube(from), Cube(to));

		public bool InArc(ScanPos from, ScanPos to, ScanDirection direction) {
			float centre = direction == ScanDirection.North ? HexGeometry.ArcNorth
				: direction == ScanDirection.East ? HexGeometry.ArcEast
				: direction == ScanDirection.South ? HexGeometry.ArcSouth
				: HexGeometry.ArcWest;
			return HexGeometry.BearingInArc(Cube(from), Cube(to), centre, HexGeometry.QuarterArc);
		}

		public void Displacement(ScanPos from, ScanPos to, out double right, out double up) {
			var displacement = HexGeometry.Displacement(Cube(from), Cube(to));
			right = displacement.x;
			up = displacement.y;
		}

		public string CoordinateString(ScanPos position) => HexGeometry.Coordinates(Cube(position));

		public string DirectionName(ScanDirection direction)
			=> HexGeometry.DirectionText(direction == ScanDirection.North ? "n"
				: direction == ScanDirection.East ? "e"
				: direction == ScanDirection.South ? "s" : "w");
	}
}
