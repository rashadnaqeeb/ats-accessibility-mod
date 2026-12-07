using System;

namespace ATSAccessibility.Map {
	/// <summary>
	/// Hex grid arithmetic for the world map, ported from the Civ V mod's HexGeom and turned from
	/// pointy-topped to flat-topped. Pure numbers: no game, no Unity, no strings, so it is unit
	/// tested (<c>tests/HexMathTests.cs</c>). <see cref="HexGeometry"/> is the face the mod uses.
	///
	/// Coordinates are the game's cube coordinates (x + y + z = 0); a displacement is given by its
	/// x and z. The game lays hexes out flat-topped (<c>WorldMapUtils.AxialToWorld</c>, measured on
	/// screen): a hex has a neighbour straight up and straight down, and none straight left or right.
	/// </summary>
	public static class HexMath {
		/// <summary>One of the six neighbour steps.</summary>
		public struct Step {
			public readonly string Id;
			public readonly int X, Y, Z;
			public Step(string id, int x, int y, int z) { Id = id; X = x; Y = y; Z = z; }
		}

		// THE LAYOUT, in one place: the six neighbours clockwise from north. The direction names
		// (HexGeometry) and the cursor keys (HexMap) are keyed by these ids, and the decomposition
		// below is solved from these offsets, so a different layout is a change to this table.
		public const int N = 0, NE = 1, SE = 2, S = 3, SW = 4, NW = 5;

		public static readonly Step[] Steps = {
			new Step("n", 0, -1, 1),
			new Step("ne", 1, -1, 0),
			new Step("se", 1, 0, -1),
			new Step("s", 0, 1, -1),
			new Step("sw", -1, 1, 0),
			new Step("nw", -1, 0, 1),
		};

		/// <summary>The eight compass points, counter-clockwise from east: the order
		/// <see cref="CompassPoint"/> answers in. East and west are compass points only; no single
		/// step goes there.</summary>
		public static readonly string[] Compass = { "e", "ne", "n", "nw", "w", "sw", "s", "se" };

		/// <summary>Steps between two hexes whose displacement is (dx, dz).</summary>
		public static int Distance(int dx, int dz) {
			int dy = -dx - dz;
			return (Math.Abs(dx) + Math.Abs(dy) + Math.Abs(dz)) / 2;
		}

		/// <summary>A displacement as steps along the two neighbouring directions that span it:
		/// how many of each of the six, indexed like <see cref="Steps"/>. At most two are non-zero,
		/// and they are adjacent. All zero for no displacement.</summary>
		public static int[] Decompose(int dx, int dz) {
			var counts = new int[Steps.Length];
			if (dx == 0 && dz == 0) return counts;
			for (int i = 0; i < Steps.Length; i++) {
				int j = (i + 1) % Steps.Length;
				Step u = Steps[i], v = Steps[j];
				// Solve a*u + b*v = (dx, dz) in the x and z components.
				int det = u.X * v.Z - u.Z * v.X;
				if (det == 0) continue;
				int a = (dx * v.Z - dz * v.X) / det;
				int b = (u.X * dz - u.Z * dx) / det;
				if (a < 0 || b < 0) continue;
				counts[i] = a;
				counts[j] = b;
				return counts;
			}
			return counts;
		}

		/// <summary>The displacement in columns and rows: columns to the right, rows up, with the
		/// half-row shift of every other column applied, so one step north-east is (1, 0.5). Raw
		/// grid units, not scaled to the screen: a beep maps columns to pan and rows to pitch.</summary>
		public static void Displacement(int dx, int dz, out double columns, out double rows) {
			columns = dx;
			rows = dz + 0.5 * dx;
		}

		// A column is 1.5 hex sizes wide and a row is sqrt(3) hex sizes tall (AxialToWorld).
		private const double ColumnWidth = 1.5;
		private static readonly double RowHeight = Math.Sqrt(3.0);

		/// <summary>The bearing of a displacement as it lies on the screen, in radians
		/// counter-clockwise from east, in [0, 2 pi). Null for no displacement.</summary>
		public static double? BearingAngle(int dx, int dz) {
			if (dx == 0 && dz == 0) return null;
			Displacement(dx, dz, out double columns, out double rows);
			double angle = Math.Atan2(rows * RowHeight, columns * ColumnWidth);
			if (angle < 0) angle += 2 * Math.PI;
			return angle;
		}

		/// <summary>The nearest of the eight compass points to a displacement: an index into
		/// <see cref="Compass"/>, or -1 for no displacement.</summary>
		public static int CompassPoint(int dx, int dz) {
			double? angle = BearingAngle(dx, dz);
			if (angle == null) return -1;
			return (int)Math.Floor(angle.Value / (Math.PI / 4) + 0.5) % 8;
		}

		/// <summary>The spoken coordinates of a hex relative to an origin: column, and row with the
		/// half-row shift, so a hex one step north-east of the origin is (1, 0.5) and one step north
		/// is (0, 1).</summary>
		public static void Coordinates(int dx, int dz, out double column, out double row)
			=> Displacement(dx, dz, out column, out row);
	}
}
