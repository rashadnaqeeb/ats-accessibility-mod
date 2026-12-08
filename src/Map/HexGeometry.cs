using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ATSAccessibility.Map {
	/// <summary>
	/// The mod's one hex geometry for the world map: distance, direction and coordinate phrasing,
	/// ported from the Civ V mod's HexGeom. The cursor, the scanner and every readout that says
	/// where something lies go through here, so they always agree. The arithmetic is
	/// <see cref="HexMath"/>; this class adds the game's <see cref="Vector3Int"/> cube positions
	/// and the spoken words.
	///
	/// The grid is flat-topped: the six steps are north, north-east, south-east, south, south-west
	/// and north-west (<see cref="HexMath.Steps"/>, indexed by <see cref="HexMath.N"/> and the
	/// rest). East and west exist only as compass bearings.
	///
	/// Directions are spoken short ("2ne") or, with the player's setting, long ("2 northeast").
	/// </summary>
	public static class HexGeometry {
		/// <summary>The cube offset of one of the six steps.</summary>
		public static Vector3Int Offset(int direction) {
			var step = HexMath.Steps[direction];
			return new Vector3Int(step.X, step.Y, step.Z);
		}

		/// <summary>The neighbour of a hex in one of the six directions.</summary>
		public static Vector3Int Neighbour(Vector3Int position, int direction) => position + Offset(direction);

		/// <summary>Steps between two hexes.</summary>
		public static int Distance(Vector3Int from, Vector3Int to) => HexMath.Distance(to.x - from.x, to.z - from.z);

		/// <summary>The way from one hex to another as steps along the two directions that span it,
		/// clockwise from north: "2n, 3ne". Empty for the same hex; the caller says its own "here".</summary>
		public static string Path(Vector3Int from, Vector3Int to) {
			var counts = HexMath.Decompose(to.x - from.x, to.z - from.z);
			var parts = new List<string>(2);
			for (int i = 0; i < counts.Length; i++)
				if (counts[i] > 0) parts.Add(StepText(counts[i], HexMath.Steps[i].Id));
			return string.Join(", ", parts);
		}

		/// <summary>Where a hex lies from another as the player would point at it: the distance in
		/// steps and the nearest of the eight compass points, "5e". Empty for the same hex.</summary>
		public static string Bearing(Vector3Int from, Vector3Int to) {
			int point = HexMath.CompassPoint(to.x - from.x, to.z - from.z);
			return point < 0 ? "" : StepText(Distance(from, to), HexMath.Compass[point]);
		}

		/// <summary>The raw displacement in columns (x, to the right) and rows (y, up), with the
		/// half-row shift of every other column applied. For a beep's pan and pitch.</summary>
		public static Vector2 Displacement(Vector3Int from, Vector3Int to) {
			HexMath.Displacement(to.x - from.x, to.z - from.z, out double columns, out double rows);
			return new Vector2((float)columns, (float)rows);
		}

		/// <summary>The spoken coordinates of a hex, relative to the capital: column, then row, where
		/// a diagonal step lands on a half row ("1, 0.5").</summary>
		public static string Coordinates(Vector3Int position) {
			HexMath.Coordinates(position.x, position.z, out double column, out double row);
			return Loc.T("map.cursor.coordinates", new { x = Number(column), y = Number(row) });
		}

		/// <summary>The name of a direction by its id ("n", "ne", "e", ...), short or long by the
		/// player's setting.</summary>
		public static string DirectionText(string id)
			=> MapSettings.LongDirections ? Loc.T("map.dir.long." + id) : Loc.T("map.dir." + id);

		// "2ne", or "2 northeast" in long form.
		private static string StepText(int count, string id)
			=> Loc.T(MapSettings.LongDirections ? "map.dir.step.long" : "map.dir.step",
				new { count, direction = DirectionText(id) });

		// The game sets the culture to its language's, so the voice gets its own decimal sign.
		private static string Number(double value) => value.ToString("0.#", CultureInfo.CurrentCulture);
	}
}
