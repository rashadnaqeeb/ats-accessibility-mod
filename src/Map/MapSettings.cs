using ATSAccessibility.Settings;

namespace ATSAccessibility.Map {
	/// <summary>The player's map settings, shared by both maps.</summary>
	public static class MapSettings {
		private static BoolSetting _coordinates;
		private static BoolSetting _hexCoordinates;
		private static BoolSetting _longDirections;

		/// <summary>Whether every tile readout of the settlement map ends with its coordinates.</summary>
		public static bool Coordinates => _coordinates != null && _coordinates.Value;

		/// <summary>The same for the hexes of the world map.</summary>
		public static bool HexCoordinates => _hexCoordinates != null && _hexCoordinates.Value;

		/// <summary>Whether directions are spoken long ("2 northeast") instead of short ("2ne").</summary>
		public static bool LongDirections => _longDirections != null && _longDirections.Value;

		internal static void Register() {
			var category = new CategorySetting("map", "map.settings", localizationKey: "map.settings");
			_coordinates = new BoolSetting("coordinates", "map.settings.coordinates", false, "map.settings.coordinates");
			_hexCoordinates = new BoolSetting("hexCoordinates", "map.settings.hexCoordinates", false, "map.settings.hexCoordinates");
			_longDirections = new BoolSetting("longDirections", "map.settings.longDirections", false, "map.settings.longDirections");
			category.Add(_coordinates);
			category.Add(_hexCoordinates);
			category.Add(_longDirections);
			ModSettings.Root.Add(category);
		}

		internal static void Reset() {
			_coordinates = null;
			_hexCoordinates = null;
			_longDirections = null;
		}
	}
}
