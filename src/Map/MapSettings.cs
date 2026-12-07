using ATSAccessibility.Settings;

namespace ATSAccessibility.Map {
	/// <summary>The player's map settings, shared by both maps.</summary>
	public static class MapSettings {
		private static BoolSetting _coordinates;
		private static BoolSetting _longDirections;

		/// <summary>Whether every tile and hex readout ends with its coordinates (Alt+K).</summary>
		public static bool Coordinates => _coordinates != null && _coordinates.Value;

		/// <summary>Whether directions are spoken long ("2 northeast") instead of short ("2ne").</summary>
		public static bool LongDirections => _longDirections != null && _longDirections.Value;

		internal static void Register() {
			var category = new CategorySetting("map", "map.settings", localizationKey: "map.settings");
			_coordinates = new BoolSetting("coordinates", "map.settings.coordinates", false, "map.settings.coordinates");
			_longDirections = new BoolSetting("longDirections", "map.settings.longDirections", false, "map.settings.longDirections");
			category.Add(_coordinates);
			category.Add(_longDirections);
			ModSettings.Root.Add(category);
		}

		/// <summary>Alt+K on either map: flip coordinate reading and say which way.</summary>
		public static void ToggleCoordinates() {
			if (_coordinates == null) return;
			_coordinates.Set(!_coordinates.Value);
			Tts.Speak(Loc.T(_coordinates.Value ? "map.cursor.coordinates.on" : "map.cursor.coordinates.off"), interrupt: true);
		}

		internal static void Reset() {
			_coordinates = null;
			_longDirections = null;
		}
	}
}
