using ATSAccessibility.Settings;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// The scanner's settings, shared by both maps (settings path <c>scanner.*</c>). The defaults
	/// are the Civ V mod's: everything off.
	/// </summary>
	public static class ScannerSettings {
		private static BoolSetting _autoMove, _coordinates, _compass, _directionScope, _longDirections, _beep;
		private static IntSetting _beepRange;
		private static StringSetting _customSettlement, _customWorld;

		/// <summary>Every landing moves the cursor onto the entry.</summary>
		public static bool AutoMove => _autoMove != null && _autoMove.Value;
		/// <summary>Each entry is followed by its coordinates.</summary>
		public static bool Coordinates => _coordinates != null && _coordinates.Value;
		/// <summary>One distance and a compass point ("6ne") instead of steps along the axes ("3e, 3n").</summary>
		public static bool CompassDirection => _compass != null && _compass.Value;
		/// <summary>The direction keys may limit the scanner to one direction.</summary>
		public static bool DirectionScope => _directionScope != null && _directionScope.Value;
		/// <summary>Directions are spoken in full ("3 east") instead of short ("3e").</summary>
		public static bool LongDirections => _longDirections != null && _longDirections.Value;
		/// <summary>A short tone on each entry: left or right by where it is, higher or lower by how far up.</summary>
		public static bool Beep => _beep != null && _beep.Value;
		/// <summary>The distance at which the tone has faded to nothing.</summary>
		public static int BeepRange => _beepRange != null ? _beepRange.Value : 60;

		/// <summary>Where one map's custom categories are saved.</summary>
		internal static StringSetting CustomData(string scannerId)
			=> scannerId == Scanners.World.Id ? _customWorld : _customSettlement;

		internal static void Register() {
			var category = new CategorySetting("scanner", "scanner.settings", localizationKey: "scanner.settings");
			_autoMove = new BoolSetting("auto_move", "scanner.settings.auto_move", false, "scanner.settings.auto_move");
			_coordinates = new BoolSetting("coordinates", "scanner.settings.coordinates", false, "scanner.settings.coordinates");
			_compass = new BoolSetting("compass", "scanner.settings.compass", false, "scanner.settings.compass");
			_longDirections = new BoolSetting("long_directions", "scanner.settings.long_directions", false, "scanner.settings.long_directions");
			_directionScope = new BoolSetting("direction_scope", "scanner.settings.direction_scope", false, "scanner.settings.direction_scope");
			_beep = new BoolSetting("beep", "scanner.settings.beep", false, "scanner.settings.beep");
			_beepRange = new IntSetting("beep_range", "scanner.settings.beep_range", 60, 10, 200, 10, "scanner.settings.beep_range");
			// Turning the direction limit off also lifts a limit that is set.
			_directionScope.Changed += on => {
				if (on) return;
				Scanners.Settlement.ClearDirection();
				Scanners.World.ClearDirection();
			};
			category.Add(_autoMove).Add(_coordinates).Add(_compass).Add(_longDirections).Add(_directionScope).Add(_beep).Add(_beepRange);

			// The custom categories have an editor of their own, opened from here or from the map.
			category.Add(new ActionSetting("custom_settlement_edit", "scanner.settings.custom.settlement",
				"scanner.settings.custom.settlement", () => Scanners.Settlement.EditCustomCategories()));
			category.Add(new ActionSetting("custom_world_edit", "scanner.settings.custom.world",
				"scanner.settings.custom.world", () => Scanners.World.EditCustomCategories()));
			// What the editor saves: not shown in the menu.
			_customSettlement = new StringSetting("custom_settlement", "scanner.settings.custom.settlement") { Hidden = true };
			_customWorld = new StringSetting("custom_world", "scanner.settings.custom.world") { Hidden = true };
			category.Add(_customSettlement).Add(_customWorld);
			ModSettings.Root.Add(category);
		}

		internal static void Reset() {
			_autoMove = _coordinates = _compass = _directionScope = _longDirections = _beep = null;
			_beepRange = null;
			_customSettlement = _customWorld = null;
		}
	}
}
