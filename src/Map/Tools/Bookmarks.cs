using System;
using System.Collections.Generic;
using System.IO;
using ATSAccessibility.Map.Scanner;
using Eremite;
using Eremite.Controller;
using Newtonsoft.Json;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// Places the player marks to come back to: ten on the settlement map and ten on the world map,
	/// numbered 0 to 9. They are the player's own notes.
	///
	/// They are kept in <c>bookmarks.json</c> beside the settings (not in them: resetting the settings
	/// must not take the player's marks), for each profile. A settlement the game has just started
	/// clears the marks of the last one; a loaded one finds its own again by its seed and world map
	/// hex. The world map's stay until the game draws a new map at the end of a cycle, which has a
	/// seed of its own.
	///
	/// A jump goes through the scanner, so the scanner's Backspace returns from it.
	/// </summary>
	internal static class Bookmarks {
		private const int Slots = 10; // 0 to 9

		private sealed class Saved {
			public string settlement;
			public Dictionary<int, int[]> marks = new Dictionary<int, int[]>(); // by slot, the scanner's x and y
			public string world;
			public Dictionary<int, int[]> worldMarks = new Dictionary<int, int[]>();
		}

		private static object _settlement;                 // the settlement last looked at
		private static Dictionary<string, Saved> _profiles; // the file, by profile id

		private static string FilePath => Path.Combine(BepInEx.Paths.ConfigPath, "ATSAccessibility", "bookmarks.json");

		public static void RegisterInput() {
			Reset();
			Register("settlement.tools", SettlementMap.Keys, () => Scanners.Settlement, SettlementMarks);
			Register("worldmap", HexMap.Keys, () => Scanners.World, WorldMarks);
		}

		private static void Register(string prefix, MapKeys keys, Func<MapScanner> map, Func<Dictionary<int, int[]>> marks) {
			for (int i = 0; i < Slots; i++) {
				int slot = i;
				var digit = i == 0 ? Key.Digit0 : Key.Digit1 + (i - 1);
				keys.Register(prefix + ".bookmark" + i + ".set", "maptools.bind.bookmark.setNumbered", () => Set(map(), marks(), slot))
					.Fixed().AddBinding(digit, ctrl: true);
				keys.Register(prefix + ".bookmark" + i + ".jump", "maptools.bind.bookmark.jumpNumbered", () => {
					if (Have(marks(), slot, out var position)) map().JumpCursor(position);
				}).Fixed().AddBinding(digit, shift: true);
				keys.Register(prefix + ".bookmark" + i + ".way", "maptools.bind.bookmark.wayNumbered", () => {
					if (Have(marks(), slot, out var position)) map().SayWay(position);
				}).Fixed().AddBinding(digit, alt: true);
			}
		}

		public static void Reset() {
			_settlement = null;
			_profiles = null;
		}

		/// <summary>Every frame: a settlement that has just loaded gets its own marks. Not left to the
		/// first bookmark key, which may come only after a new settlement was saved and loaded.</summary>
		public static void Tick() => SettlementMarks();

		// The loaded settlement's marks, or null outside one.
		private static Dictionary<int, int[]> SettlementMarks() {
			if (!SettlementMap.Loaded) return null;
			var saved = Profile();
			object settlement = GameController.Instance;
			if (ReferenceEquals(settlement, _settlement)) return saved.marks;
			_settlement = settlement;
			var conditions = GameMB.StateService.Conditions;
			string id = conditions.seed + ":" + conditions.worldMapField;
			if (GameController.Instance.WasLoaded && saved.settlement == id && saved.marks != null) return saved.marks;
			bool had = saved.marks != null && saved.marks.Count > 0;
			saved.settlement = id;
			saved.marks = new Dictionary<int, int[]>();
			if (had) Save();
			return saved.marks;
		}

		// The world map's marks, or null away from it.
		private static Dictionary<int, int[]> WorldMarks() {
			if (!HexMap.Loaded) return null;
			var saved = Profile();
			// Asked every time: the game draws the next cycle's map with this one still open.
			string id = MB.WorldStateService.WorldState.seed.ToString();
			if (saved.world != id || saved.worldMarks == null) {
				saved.world = id;
				saved.worldMarks = new Dictionary<int, int[]>();
			}
			return saved.worldMarks;
		}

		private static Saved Profile() {
			if (_profiles == null) _profiles = Load();
			string id = MB.ProfilesService.Current.id ?? "";
			if (!_profiles.TryGetValue(id, out var saved) || saved == null) _profiles[id] = saved = new Saved();
			return saved;
		}

		private static Dictionary<string, Saved> Load() {
			try {
				if (File.Exists(FilePath))
					return JsonConvert.DeserializeObject<Dictionary<string, Saved>>(File.ReadAllText(FilePath)) ?? new Dictionary<string, Saved>();
			} catch (Exception e) {
				Main.Log?.Error("[bookmarks] could not be read (starting empty): " + e.Message);
			}
			return new Dictionary<string, Saved>();
		}

		private static void Save() {
			try {
				Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
				File.WriteAllText(FilePath, JsonConvert.SerializeObject(_profiles));
			} catch (Exception e) {
				Main.Log?.Error("[bookmarks] could not be saved: " + e.Message);
			}
		}

		private static void Set(MapScanner map, Dictionary<int, int[]> marks, int slot) {
			var cursor = map.Cursor;
			if (marks == null || cursor == null) return;
			marks[slot] = new[] { cursor.Value.X, cursor.Value.Y };
			Save();
			MapToolsRegistration.Say(Loc.T("maptools.bookmark.setNumbered", new { slot }));
		}

		private static bool Have(Dictionary<int, int[]> marks, int slot, out ScanPos position) {
			position = default(ScanPos);
			if (marks == null) return false;
			if (!marks.TryGetValue(slot, out int[] mark) || mark == null || mark.Length != 2) {
				MapToolsRegistration.Say(Loc.T("maptools.bookmark.noneNumbered", new { slot }));
				return false;
			}
			position = new ScanPos(mark[0], mark[1]);
			return true;
		}
	}
}
