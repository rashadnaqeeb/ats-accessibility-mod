using System;
using System.Collections.Generic;
using System.IO;
using ATSAccessibility.Map.Scanner;
using Eremite;
using Eremite.Controller;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// Places the player marks on the settlement map to come back to: a quick one on B, and ten
	/// numbered ones, 0 to 9. They are the player's own notes.
	///
	/// They are kept for the settlement in progress, one per profile as the game has it, in
	/// <c>bookmarks.json</c> beside the settings (not in them: resetting the settings must not
	/// take the player's marks). A settlement the game has just started clears its profile's marks
	/// and takes their place; a loaded one finds its own again by its seed and world map hex.
	///
	/// A jump goes through the scanner, so the scanner's Backspace returns from it.
	/// </summary>
	internal static class Bookmarks {
		private const int Slots = 10; // 0 to 9

		private sealed class Saved {
			public string settlement;
			public Dictionary<int, int[]> marks = new Dictionary<int, int[]>(); // by slot, x and y
		}

		private static object _settlement;                 // the loaded settlement the marks belong to
		private static Dictionary<string, Saved> _profiles; // the file, by profile id
		private static Saved _marks = new Saved();          // the loaded settlement's

		private static string FilePath => Path.Combine(BepInEx.Paths.ConfigPath, "ATSAccessibility", "bookmarks.json");

		public static void RegisterInput() {
			Reset();
			var keys = SettlementMap.Keys;
			keys.Register("settlement.tools.bookmark.set", "maptools.bind.bookmark.set", () => Set(Quick)).AddBinding(Key.B, shift: true);
			keys.Register("settlement.tools.bookmark.jump", "maptools.bind.bookmark.jump", () => Jump(Quick)).AddBinding(Key.B);
			keys.Register("settlement.tools.bookmark.way", "maptools.bind.bookmark.way", () => SayWay(Quick)).AddBinding(Key.B, alt: true);
			for (int i = 0; i < Slots; i++) {
				int slot = i;
				var digit = i == 0 ? Key.Digit0 : Key.Digit1 + (i - 1);
				keys.Register("settlement.tools.bookmark" + i + ".set", "maptools.bind.bookmark.setNumbered", () => Set(slot))
					.AddBinding(digit, ctrl: true);
				keys.Register("settlement.tools.bookmark" + i + ".jump", "maptools.bind.bookmark.jumpNumbered", () => Jump(slot))
					.AddBinding(digit, shift: true);
				keys.Register("settlement.tools.bookmark" + i + ".way", "maptools.bind.bookmark.wayNumbered", () => SayWay(slot))
					.AddBinding(digit, alt: true);
			}
		}

		public static void Reset() {
			_settlement = null;
			_profiles = null;
			_marks = new Saved();
		}

		/// <summary>Every frame: a settlement that has just loaded gets its own marks. Not left to the
		/// first bookmark key, which may come only after a new settlement was saved and loaded.</summary>
		public static void Tick() => Ready();

		private static bool Ready() {
			if (!SettlementMap.Loaded) return false;
			object settlement = GameController.Instance;
			if (ReferenceEquals(settlement, _settlement)) return true;
			_settlement = settlement;
			if (_profiles == null) _profiles = Load();
			var conditions = GameMB.StateService.Conditions;
			string profile = MB.ProfilesService.Current.id ?? "", id = conditions.seed + ":" + conditions.worldMapField;
			if (!GameController.Instance.WasLoaded || !_profiles.TryGetValue(profile, out _marks) || _marks?.marks == null || _marks.settlement != id) {
				_marks = new Saved { settlement = id };
				bool had = _profiles.ContainsKey(profile);
				_profiles[profile] = _marks;
				if (had) Save();
			}
			return true;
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

		// The quick bookmark's slot number, apart from the numbered ones, 0 to 9.
		private const int Quick = -1;

		private static void Set(int slot) {
			if (!Ready()) return;
			var position = SettlementMap.Cursor.Position;
			_marks.marks[slot] = new[] { position.x, position.y };
			Save();
			MapToolsRegistration.Say(slot == Quick ? Loc.T("maptools.bookmark.set") : Loc.T("maptools.bookmark.setNumbered", new { slot }));
		}

		private static bool Have(int slot, out Vector2Int position) {
			position = default(Vector2Int);
			if (!Ready()) return false;
			if (!_marks.marks.TryGetValue(slot, out int[] mark) || mark == null || mark.Length != 2) {
				MapToolsRegistration.Say(slot == Quick ? Loc.T("maptools.bookmark.none") : Loc.T("maptools.bookmark.noneNumbered", new { slot }));
				return false;
			}
			position = new Vector2Int(mark[0], mark[1]);
			return true;
		}

		private static void Jump(int slot) {
			if (Have(slot, out var position)) Scanners.Settlement.JumpCursor(SettlementScan.Pos(position));
		}

		private static void SayWay(int slot) {
			if (Have(slot, out var position)) MapToolsRegistration.Say(Way.Between(SettlementMap.Cursor.Position, position));
		}
	}
}
