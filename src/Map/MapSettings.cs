using ATSAccessibility.Settings;

namespace ATSAccessibility.Map {
	/// <summary>The player's map settings, shared by both maps.</summary>
	public static class MapSettings {
		private static BoolSetting _coordinates;
		private static BoolSetting _hexCoordinates;
		private static BoolSetting _longDirections;
		private static BoolSetting _footsteps;
		private static IntSetting _footstepVolume;

		/// <summary>Whether every tile readout of the settlement map ends with its coordinates.</summary>
		public static bool Coordinates => _coordinates != null && _coordinates.Value;

		/// <summary>The same for the hexes of the world map.</summary>
		public static bool HexCoordinates => _hexCoordinates != null && _hexCoordinates.Value;

		/// <summary>Whether directions are spoken long ("2 northeast") instead of short ("2ne").</summary>
		public static bool LongDirections => _longDirections != null && _longDirections.Value;

		/// <summary>Whether the settlement map cursor plays a footstep sound on each arrow.</summary>
		public static bool Footsteps => _footsteps != null && _footsteps.Value;

		/// <summary>The footstep sounds' volume, 0 to 100. At 50 they play as the files are; 100 is
		/// twice as loud.</summary>
		public static int FootstepVolume => _footstepVolume != null ? _footstepVolume.Value : 50;

		internal static void Register() {
			var category = new CategorySetting("map", "map.settings", localizationKey: "map.settings");
			_coordinates = new BoolSetting("coordinates", "map.settings.coordinates", true, "map.settings.coordinates");
			_hexCoordinates = new BoolSetting("hexCoordinates", "map.settings.hexCoordinates", true, "map.settings.hexCoordinates");
			_longDirections = new BoolSetting("longDirections", "map.settings.longDirections", false, "map.settings.longDirections");
			category.Add(_coordinates);
			category.Add(_hexCoordinates);
			_footsteps = new BoolSetting("footsteps", "map.settings.footsteps", true, "map.settings.footsteps");
			_footstepVolume = new IntSetting("footstepVolume", "map.settings.footstepVolume", 50, 0, 100, 5, "map.settings.footstepVolume");
			_footstepVolume.VisibleWhen = () => Footsteps;
			category.Add(_longDirections);
			category.Add(_footsteps);
			category.Add(_footstepVolume);
			ModSettings.Root.Add(category);
		}

		internal static void Reset() {
			_coordinates = null;
			_hexCoordinates = null;
			_longDirections = null;
			_footsteps = null;
			_footstepVolume = null;
		}
	}
}
