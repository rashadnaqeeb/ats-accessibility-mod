using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings;
using Eremite.Services;
using UnityEngine;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// Moving a building, while the game is in its moving mode. The game's <c>BuildingMover</c>
	/// has already paid the cost, lifted the building off the grid and made a copy that follows
	/// the pointer; putting the copy down moves the real building, and leaving the mode puts it
	/// back and refunds the cost. This mode drives the copy with the cursor.
	///
	/// Started by M on the map or by the building panel's own Move button: either way the game's
	/// mode turns on and <see cref="BuildTools"/> enters this.
	/// </summary>
	internal sealed class MoveMode: GameMode {
		private Building _original;     // the building being moved: lifted, hidden
		private bool _clicked;          // a click is armed
		private Vector2Int _clickedAt;
		private bool _moved;
		private Vector2Int? _confirmAt; // a paid move asks for Space twice on the same tile

		public override bool GameOn => GameMB.ModeService.BuildingMovingMode.Value;

		// The copy: the mover keeps it to itself, but the game's input service holds the object
		// being placed as its focus (GameInputService.ObjectFocused, from Building.StartPlacing).
		protected override Building Ghost {
			get {
				var focus = (GameMB.GameInputService as GameInputService)?.currentFocus as Building;
				return focus != null && !focus.BuildingState.placed ? focus : null;
			}
		}

		/// <summary>"5 Planks": what moving the building costs.</summary>
		public static string Cost(Building building) {
			var cost = building.BuildingModel.movingCost.ToGood();
			var good = Eremite.MB.Settings.GetGood(cost.name);
			return GameData.Amount(cost.amount, good != null ? good.displayName.Text : cost.name);
		}

		protected override void Started() {
			foreach (var building in GameMB.BuildingsService.Buildings.Values) {
				if (building != null && building.BuildingState.lifted) { _original = building; break; }
			}
			GamePointer.Sync();
			FollowPointer();
			var ghost = Ghost;
			string name = _original != null ? _original.DisplayName : ghost != null ? ghost.DisplayName : "";
			string shape = ghost != null ? Shape(ghost, withVerdict: false) : "";
			// The mover has taken the cost already; leaving the mode gives it back.
			bool paid = _original != null && GameMB.ConstructionService.HasMovingCost(_original);
			MapToolsRegistration.Say(paid
				? Loc.T("maptools.move.start.paid", new { name, cost = Cost(_original), shape })
				: Loc.T("maptools.move.start", new { name, shape }));
		}

		public override void CursorMoved(Vector2Int tile) {
			base.CursorMoved(tile);
			_confirmAt = null;
		}

		protected override void Reshaped() => _confirmAt = null;

		public override string TilePrefix(TileInfo tile) {
			var ghost = Ghost;
			return ghost == null ? null : Footprint.Short(Footprint.CheckAt(ghost, tile.Position), tile.Position);
		}

		// Nothing is removed while a building is in the air. (While placing, Shift+Space still
		// removes what is under the cursor, as in the old mod: a road laid wrong.)
		public override bool OnKey(string actionKey) => actionKey == BuildTools.Destroy || base.OnKey(actionKey);

		protected override void Place(bool finish) {
			var ghost = Ghost;
			if (ghost == null || _clicked) return;
			if (!Accepts(ghost)) return;
			var cursor = SettlementMap.Cursor.Position;
			// As in the old mod: a move that costs something is confirmed with a second press.
			if (_original != null && GameMB.ConstructionService.HasMovingCost(_original) && _confirmAt != cursor) {
				_confirmAt = cursor;
				MapToolsRegistration.Say(Loc.T("maptools.move.confirm", new { cost = Cost(_original) }));
				return;
			}
			_clicked = true;
			_clickedAt = cursor;
			GamePointer.Click();
		}

		public override void Watch() {
			if (!_clicked) return;
			bool done = _original != null && !_original.IsRemoved.Value && !_original.BuildingState.lifted
				&& _original.Field == _clickedAt;
			if (done) {
				_clicked = false;
				_moved = true;
				GamePointer.Unclick();
				MapToolsRegistration.Say(Loc.T("maptools.move.moved", new { name = _original.DisplayName }));
			} else if (!GamePointer.Clicking) {
				_clicked = false;
			}
		}

		protected override void Left(MapModeEnd end) {
			if (_moved || end == MapModeEnd.Replaced) return;
			// Escape answers a key. Anything else that ended the move (the building was destroyed,
			// the game changed mode) waits its turn.
			Tts.Speak(Loc.T("maptools.move.cancelled"), interrupt: end == MapModeEnd.Cancelled);
		}
	}
}
