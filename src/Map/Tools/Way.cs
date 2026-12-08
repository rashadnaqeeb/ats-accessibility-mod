using ATSAccessibility.Map.Scanner;
using UnityEngine;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// The way from one settlement tile to another, in the scanner's words ("3e, 5n", or
	/// "3 east, 5 north" with the player's long directions setting), so every map tool says a
	/// direction the same way.
	/// </summary>
	internal static class Way {
		private static readonly SquareGeometry Geometry
			= new SquareGeometry(new ScanDirectionWords(ScanText.Instance, () => MapSettings.LongDirections));

		/// <summary>Steps east or west, then north or south. "here" for the same tile.</summary>
		public static string Between(Vector2Int from, Vector2Int to)
			=> from == to ? Loc.T("scanner.here") : Geometry.DirectionString(SettlementScan.Pos(from), SettlementScan.Pos(to));

		/// <summary>A side of something, as a whole word: "south". <paramref name="point"/> is one
		/// of n, e, s, w.</summary>
		// loc-used: map.dir.long.*
		public static string Side(string point) => Loc.T("map.dir.long." + point);
	}
}
