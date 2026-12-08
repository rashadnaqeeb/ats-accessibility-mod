using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Controller;
using Eremite.View.HUD;
using UnityEngine;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// Placing what the player chose in the build menu, while the game is in its construction
	/// mode. The game's build menu (<c>BuildingsPanel</c>) holds the request; this mode reads it
	/// live and drives it.
	///
	/// A building: the game's ghost follows the cursor. Space puts it down and keeps placing, Enter
	/// puts it down and leaves. The game itself keeps placing only what it
	/// marks repeatable (or with its "continuous" key held), so after a Space that ended the
	/// game's mode this mode asks for the same building again, exactly as the game's own repeat
	/// does.
	///
	/// A road or a farm field: the game has no ghost, it drags from one tile to another (a path
	/// for roads, a rectangle for fields). Space marks the start, Space again lays to the cursor.
	/// The two ends are given to the game's own planner and request, which decide the tiles, the
	/// upgrade of an older road and the sound.
	/// </summary>
	internal sealed class PlacementMode: GameMode {
		private BuildingModel _model;   // what the mode last said it was placing
		private Building _pending;      // the ghost a click is armed for
		private bool _finish;           // leave once the pending placement is done
		private bool _placed;           // something was placed since the mode began
		private bool _expected;         // the game's mode is about to end by this mode's doing

		// A road or a field in progress.
		private Vector2Int? _anchor;
		private int _layFrame = -1;     // the frame Space asked to lay to the cursor, while the path settles
		private int _movedFrame;
		private List<Vector2Int> _lastPath;

		public override bool GameOn => GameMB.ModeService.BuildingConstructionMode.Value;

		private static IBuildingRequest Request => BuildTools.Panel != null ? BuildTools.Panel.currentRequest : null;
		private static GroupRequest Group => Request as GroupRequest;

		protected override Building Ghost {
			get {
				var building = (Request as BuildingRequest)?.currentBuilding;
				return building != null ? building : null; // a destroyed ghost reads as none
			}
		}

		protected override void Started() => Introduce();

		// Say what is being placed. Also when the player picks another building from the build
		// menu with this mode still active: the game swaps its request, the mode stays.
		private void Introduce() {
			var request = Request;
			_model = request?.Model;
			_anchor = null;
			_layFrame = -1;
			_pending = null;
			if (_model == null) return;
			string name = _model.displayName.Text;
			var ghost = Ghost;
			if (ghost != null) {
				GamePointer.Sync();
				FollowPointer();
				MapToolsRegistration.Say(Short(Loc.T("maptools.place.start", new { name, shape = Shape(ghost, withVerdict: true) })));
			} else {
				MapToolsRegistration.Say(Loc.T(request is FieldRequest ? "maptools.place.start.area" : "maptools.place.start.path", new { name, key = Input.InputManager.KeyOf(ModeKeys.Place) }));
			}
		}

		public override void CursorMoved(Vector2Int tile) {
			base.CursorMoved(tile);
			_movedFrame = Time.frameCount;
		}

		public override string TilePrefix(TileInfo tile) {
			var ghost = Ghost;
			if (ghost != null) return Footprint.Short(Footprint.CheckAt(ghost, tile.Position), tile.Position);
			var group = Group;
			if (group == null) return null;
			if (_anchor == tile.Position) return Loc.T("maptools.place.anchor");
			return CanTake(group, tile.Position) ? null : Loc.T("maptools.place.no.blocked");
		}

		// Whether a road or a field can go on a tile: the request's and the planner's own tests.
		private static bool CanTake(GroupRequest group, Vector2Int tile) {
			if (!GameMB.MapService.InBounds(tile)) return false;
			switch (group) {
				case RoadRequest road: return road.CanSpawn(tile);
				case FieldRequest _: return group.planner is FieldsPlanner fields && fields.IsAvaiable(tile.x, tile.y);
				default: return true;
			}
		}

		protected override void Place(bool finish) {
			var ghost = Ghost;
			if (ghost != null) PlaceBuilding(ghost, finish);
			else if (Group != null) PlaceGroup(Group, finish);
		}

		// ---- a building ----

		private void PlaceBuilding(Building ghost, bool finish) {
			if (_pending != null) return; // the last click is still on its way
			if (!Accepts(ghost)) return;
			_pending = ghost;
			_finish = finish;
			GamePointer.Click();
		}

		public override void Watch() {
			var request = Request;
			if (request != null && request.Model != _model) Introduce();
			WatchClick();
			WatchLay();
		}

		private void WatchClick() {
			if (_pending == null) return;
			var ghost = _pending;
			bool gone = ghost == null || ghost.IsRemoved.Value;
			if (!gone && ghost.BuildingState.placed) {
				_pending = null;
				GamePointer.Unclick();
				Done(Loc.T("maptools.place.placed", new { name = ghost.DisplayName }));
			} else if (gone || !GamePointer.Clicking) {
				// The game did not take the click (it was cancelled meanwhile).
				_pending = null;
				GamePointer.Unclick();
			}
		}

		// Something was placed: say it, then stay or leave.
		private void Done(string line) {
			_placed = true;
			if (_model != null && !GameMB.ConstructionService.CanConstruct(_model))
				line = line + ". " + Loc.T("maptools.place.maxReached", new { name = _model.displayName.Text });
			else if (!_finish) line = Short(line);
			MapToolsRegistration.Say(line);
			GoOn();
		}

		// The goods the next one lacks, which the game draws in red beside the unplaced building. It
		// can be placed all the same, and waits for them.
		private string Short(string line) {
			if (_model == null) return line;
			var goods = new List<string>();
			foreach (var good in GameMB.ConstructionService.GetConstructionCostFor(_model))
				if (GameMB.StorageService.GetAmount(good.name) < good.amount) goods.Add(UI.Controls.Spoken.Good(good));
			return goods.Count == 0 ? line : line + ". " + Loc.T("maptools.place.short", new { goods = string.Join(", ", goods) });
		}

		// After the game has dealt with a placement: leave when Enter asked for that, else keep
		// placing.
		private void GoOn() {
			if (_finish) {
				_finish = false;
				_expected = true;
				if (GameOn) CancelGame();
				return;
			}
			// Space keeps placing. The game has already decided by now: it goes on by itself with
			// what it marks repeatable, and has left its mode otherwise. Then ask for the same
			// building again, which is all the game's own repeat does (BuildingsPanel.Repeat).
			if (GameOn) return;
			if (_model != null && GameMB.ConstructionService.CanConstruct(_model))
				GameMB.GameBlackboardService.BuildingConstructionRequested.OnNext(_model);
			else
				_expected = true;
		}

		// ---- a road or a field ----

		private void PlaceGroup(GroupRequest group, bool finish) {
			if (_layFrame >= 0) return;
			var cursor = SettlementMap.Cursor.Position;
			GamePointer.Sync();
			if (_anchor == null) {
				// What GroupRequest.Update does when the mouse button goes down.
				group.started = true;
				group.planner.SetUp();
				_anchor = cursor;
				_lastPath = null;
				if (!finish) {
					MapToolsRegistration.Say(Loc.T("maptools.place.anchor.set"));
					return;
				}
			}
			_finish = finish;
			_layFrame = Time.frameCount;
		}

		// What GroupRequest.Update does when the mouse button comes up, once the planner has caught
		// up with the cursor: a road's path is found on another thread and arrives a frame or two
		// after the pointer last moved.
		private void WatchLay() {
			if (_layFrame < 0) return;
			var group = Group;
			if (group == null || _anchor == null) { _layFrame = -1; _anchor = null; return; }
			List<Vector2Int> tiles;
			if (group.planner is FieldsPlanner fields) {
				fields.UpdateSelection();
				tiles = fields.GetPositions();
			} else {
				tiles = group.planner.GetPositions();
				int frame = Time.frameCount;
				var cursor = SettlementMap.Cursor.Position;
				var anchor = _anchor.Value;
				// The planner keeps its last path until the next one arrives, so the path must be
				// the one asked for: from the start to the cursor. A start or an end that cannot be
				// walked gives a path to the nearest tile that can; that one is taken after a wait.
				bool exact = anchor == cursor
					|| (tiles.Count > 0 && tiles[0] == anchor && tiles[tiles.Count - 1] == cursor);
				int since = frame - Mathf.Max(_movedFrame, _layFrame);
				bool settled = frame > _layFrame && Same(tiles, _lastPath) && (exact ? since >= 1 : since >= 30);
				_lastPath = tiles;
				if (!settled && frame < _layFrame + 120) return;
			}
			int count = 0;
			foreach (var tile in tiles) if (CanTake(group, tile)) count++;
			string name = group.Model.displayName.Text;
			_layFrame = -1;
			_anchor = null;
			var planner = group.planner;
			group.Construct(tiles);
			planner.Cancel();
			if (count == 0) {
				_finish = false;
				Eremite.MB.SoundsManager.PlayFailedSound();
				MapToolsRegistration.Say(Loc.T("maptools.place.none"));
				GoOn(); // the game counts an empty drag as done too
				return;
			}
			Done(Loc.T(count == 1 ? "maptools.place.placed" : "maptools.place.placedMany", new { name, count }));
		}

		private static bool Same(List<Vector2Int> a, List<Vector2Int> b) {
			if (a == null || b == null || a.Count != b.Count) return false;
			for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
			return true;
		}

		// Escape with a start marked steps back to no start; otherwise it leaves.
		public override bool OnCancel() {
			if (_anchor == null) return false;
			var group = Group;
			if (group != null) {
				group.planner.Cancel();
				group.started = false;
			}
			_anchor = null;
			_layFrame = -1;
			MapToolsRegistration.Say(Loc.T("maptools.place.anchor.cleared"));
			return true;
		}

		protected override void Left(MapModeEnd end) {
			if (end == MapModeEnd.Cancelled) {
				// Escape after something was placed ends the placing; only with nothing placed is
				// it a cancellation.
				MapToolsRegistration.Say(Loc.T(_placed ? "maptools.place.ended" : "maptools.place.cancelled"));
				return;
			}
			if (end == MapModeEnd.Replaced || _expected) return;
			// The game or something else ended it: not an answer to a key, so it waits its turn.
			Tts.Speak(Loc.T(_placed ? "maptools.place.ended" : "maptools.place.cancelled"));
		}
	}
}
