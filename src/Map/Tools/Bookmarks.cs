using ATSAccessibility.Map.Scanner;
using Eremite.Controller;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// Places the player marks on the settlement map to come back to: a quick one on B, and nine
	/// numbered ones. They are the player's own notes and belong to one loaded settlement.
	///
	/// A jump goes through the scanner, so the scanner's Backspace returns from it.
	/// </summary>
	internal static class Bookmarks {
		private const int Slots = 9;

		private static object _settlement; // the settlement the marks belong to
		private static Vector2Int? _quick;
		private static readonly Vector2Int?[] _numbered = new Vector2Int?[Slots + 1];

		public static void RegisterInput() {
			Reset();
			var keys = SettlementMap.Keys;
			keys.Register("settlement.tools.bookmark.set", "maptools.bind.bookmark.set", () => Set(0)).AddBinding(Key.B, shift: true);
			keys.Register("settlement.tools.bookmark.jump", "maptools.bind.bookmark.jump", () => Jump(0)).AddBinding(Key.B);
			keys.Register("settlement.tools.bookmark.way", "maptools.bind.bookmark.way", () => SayWay(0)).AddBinding(Key.B, alt: true);
			// 1 to 9. Shift+0 is the scanner's.
			for (int i = 1; i <= Slots; i++) {
				int slot = i;
				var digit = Key.Digit1 + (i - 1);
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

		private static Vector2Int? Get(int slot) => slot == 0 ? _quick : _numbered[slot];

		private static void Set(int slot) {
			if (!Ready()) return;
			var position = SettlementMap.Cursor.Position;
			if (slot == 0) _quick = position; else _numbered[slot] = position;
			MapToolsRegistration.Say(slot == 0 ? Loc.T("maptools.bookmark.set") : Loc.T("maptools.bookmark.setNumbered", new { slot }));
		}

		private static bool Have(int slot, out Vector2Int position) {
			position = default(Vector2Int);
			if (!Ready()) return false;
			var mark = Get(slot);
			if (mark == null) {
				MapToolsRegistration.Say(slot == 0 ? Loc.T("maptools.bookmark.none") : Loc.T("maptools.bookmark.noneNumbered", new { slot }));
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
