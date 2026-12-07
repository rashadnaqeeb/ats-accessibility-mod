using ATSAccessibility.Map.Scanner;
using Eremite.Controller;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// Places the player marks on the settlement map to come back to: a quick one on B, and nine
	/// numbered ones, 0 to 9. They are the player's own notes and belong to one loaded settlement.
	///
	/// A jump goes through the scanner, so the scanner's Backspace returns from it.
	/// </summary>
	internal static class Bookmarks {
		private const int Slots = 10; // 0 to 9

		private static object _settlement; // the settlement the marks belong to
		private static readonly Vector2Int?[] _numbered = new Vector2Int?[Slots];
		private static Vector2Int? _quick;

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
					.AddBinding(digit, ctrl: true).Grouped("bookmarks");
				keys.Register("settlement.tools.bookmark" + i + ".jump", "maptools.bind.bookmark.jumpNumbered", () => Jump(slot))
					.AddBinding(digit, shift: true).Grouped("bookmarks");
				keys.Register("settlement.tools.bookmark" + i + ".way", "maptools.bind.bookmark.wayNumbered", () => SayWay(slot))
					.AddBinding(digit, alt: true).Grouped("bookmarks");
			}
		}

		public static void Reset() {
			_settlement = null;
			Clear();
		}

		private static void Clear() {
			_quick = null;
			for (int i = 0; i < _numbered.Length; i++) _numbered[i] = null;
		}

		// Marks from another settlement mean nothing on this map.
		private static bool Ready() {
			if (!SettlementMap.Loaded) return false;
			object settlement = GameController.Instance;
			if (!ReferenceEquals(settlement, _settlement)) {
				_settlement = settlement;
				Clear();
			}
			return true;
		}

		// The quick bookmark's slot number, apart from the numbered ones, 0 to 9.
		private const int Quick = -1;

		private static Vector2Int? Get(int slot) => slot == Quick ? _quick : _numbered[slot];

		private static void Set(int slot) {
			if (!Ready()) return;
			var position = SettlementMap.Cursor.Position;
			if (slot == Quick) _quick = position; else _numbered[slot] = position;
			MapToolsRegistration.Say(slot == Quick ? Loc.T("maptools.bookmark.set") : Loc.T("maptools.bookmark.setNumbered", new { slot }));
		}

		private static bool Have(int slot, out Vector2Int position) {
			position = default(Vector2Int);
			if (!Ready()) return false;
			var mark = Get(slot);
			if (mark == null) {
				MapToolsRegistration.Say(slot == Quick ? Loc.T("maptools.bookmark.none") : Loc.T("maptools.bookmark.noneNumbered", new { slot }));
				return false;
			}
			position = mark.Value;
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
