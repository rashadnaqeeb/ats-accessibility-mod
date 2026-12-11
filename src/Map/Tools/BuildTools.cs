using System;
using Eremite;
using Eremite.Buildings;
using Eremite.MapObjects;
using Eremite.Services;
using Eremite.View.HUD.Construction;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// Building on the map: the keys that act on the building under the cursor (move, rotate,
	/// mirror, copy, pause, destroy, where its entrance is), the way a placement starts, and the watch that
	/// takes up the game's own construction and moving modes as map modes.
	///
	/// These keys have no control to press: on the bare map the game does them with a hotkey over
	/// the building under the mouse (<c>BuildingsInputController</c>) or with its removal tool.
	/// Each makes the same checks and the same call as the game's own handler, named at the call.
	/// </summary>
	internal static class BuildTools {
		public const string Move = "settlement.tools.move";
		public const string Rotate = "settlement.tools.rotate";
		public const string Mirror = "settlement.tools.mirror";
		public const string Destroy = "settlement.tools.destroy";
		public const string Entrance = "settlement.tools.entrance";

		public static void RegisterInput() {
			_panel = null;
			_refused = false;
			var keys = SettlementMap.Keys;
			keys.Register(Move, "maptools.bind.move", MoveHere).AddBinding(Key.M);
			keys.Register(Rotate, "maptools.bind.rotate", () => RotateHere(clockwise: true)).AddBinding(Key.R);
			keys.Register(Mirror, "maptools.bind.mirror", MirrorHere).AddBinding(Key.F);
			// With Shift held the game removes a building without asking, as its popup says.
			keys.Register(Destroy, "maptools.bind.destroy", DestroyHere).AddBinding(Key.Delete).AddBinding(Key.Delete, shift: true);
			keys.Register("settlement.tools.copy", "maptools.bind.copy", CopyHere).AddBinding(Key.C);
			keys.Register("settlement.tools.sleep", "maptools.bind.sleep", SleepHere).AddBinding(Key.D, ctrl: true);
			keys.Register(Entrance, "maptools.bind.entrance", EntranceHere).AddBinding(Key.E);
		}

		public static void RegisterScreens() {
			SettlementMap.SetPlacementStarter(StartPlacing);
			SettlementMap.Cursor.Moved += tile => (SettlementMap.Modes.Current as GameMode)?.CursorMoved(tile);
			// Whether the building fits, before everything else the tile says. Under fog too.
			TileReadout.Add("maptools.placement", TileReadout.Order.Prefix,
				tile => (SettlementMap.Modes.Current as GameMode)?.TilePrefix(tile), PieceVisibility.Both);
		}

		// ---- the game's modes, taken up as map modes ----

		private static BuildingsPanel _panel;
		private static bool _refused; // a mode of ours could not start for the game's mode now on

		/// <summary>The game's build menu, which holds the placement in progress.</summary>
		public static BuildingsPanel Panel {
			get {
				// Nothing in the game holds it, so it is found once per settlement and kept.
				if (_panel == null && SettlementMap.Loaded) _panel = UnityEngine.Object.FindObjectOfType<BuildingsPanel>();
				return _panel;
			}
		}

		public static void Tick() {
			if (!SettlementMap.Loaded) {
				_panel = null;
				_refused = false;
				_removing = null;
				return;
			}
			WatchRemoval();
			var current = SettlementMap.Modes.Current as GameMode;
			// The pointer is the cursor only for as long as a mode of ours drives the game.
			if (current == null && GamePointer.Held) GamePointer.Release();
			current?.Watch();

			var game = GameMB.ModeService;
			bool placing = game.BuildingConstructionMode.Value, moving = game.BuildingMovingMode.Value;
			if (!placing && !moving) {
				_refused = false;
				(SettlementMap.Modes.Current as GameMode)?.EndedByGame();
				return;
			}
			var mode = SettlementMap.Modes.Current;
			if (placing ? mode is PlacementMode : mode is MoveMode) return;
			if (_refused) return;
			try {
				SettlementMap.Modes.Enter(placing ? (MapMode)new PlacementMode() : new MoveMode());
			} catch (Exception e) {
				_refused = true;
				Main.Log?.Error("[maptools] could not take up the game's " + (placing ? "construction" : "moving") + " mode: " + e);
			}
		}

		public static void Dispose() {
			_panel = null;
			_refused = false;
			_removing = null;
		}

		// ---- a removal the game is asking about ----

		// The thing Delete asked the game to remove, until the game has removed it or the
		// player has said no in the game's popup. Only to say "removed" when it goes.
		private static UnityEngine.Object _removing;
		private static Vector2Int _removingAt;
		private static string _removingName;
		private static bool _removingAsked;   // the game's popup has been seen
		private static int _removingFrame;

		private static void Removing(UnityEngine.Object thing, Vector2Int tile, string name) {
			_removing = thing;
			_removingAt = tile;
			_removingName = name;
			_removingAsked = false;
			_removingFrame = Time.frameCount;
			WatchRemoval(); // a building that needs no confirmation is gone already
		}

		private static void WatchRemoval() {
			if (ReferenceEquals(_removing, null)) return;
			var there = TileInfo.At(_removingAt);
			bool gone = _removing == null || there == null || !ReferenceEquals(there.Object, _removing);
			if (gone) {
				_removing = null;
				// The answer to the player's Delete interrupts. After their Yes in the game's
				// popup it follows the "Map" the closing popup leaves behind, and does not cut it.
				Tts.Speak(Loc.T("maptools.destroy.removed", new { name = _removingName }), interrupt: !_removingAsked);
			} else if (Eremite.MB.PopupsService.AnyPopupActive()) {
				_removingAsked = true;
			} else if (_removingAsked || Time.frameCount > _removingFrame + 30) {
				_removing = null; // the player said no, or the game refused
			}
		}

		// ---- starting a placement ----

		// The build menu's way in (SettlementMap.BeginPlacement). What the game's own panels do to
		// offer a building (a deposit's "build a camp here", a farm's "Farm Field"): raise
		// BuildingConstructionRequested, which the game's build menu answers by starting its
		// placement. The watch above then takes it up.
		private static bool StartPlacing(BuildingModel model) {
			if (model == null || !SettlementMap.Loaded) return false;
			// A refusal is the caller's to speak (it knows the game's own reason,
			// BuildingModel.GetConstructionBlockDesc): here it is only answered.
			if (!GameMB.GameContentService.IsUnlocked(model) && !DebugModes.Construction) return false;
			if (!GameMB.ConstructionService.CanConstruct(model)) return false;
			// Before the game makes its building, so that it starts on the cursor's tile.
			if (!GamePointer.Hold()) return false;
			try {
				GameMB.GameBlackboardService.BuildingConstructionRequested.OnNext(model);
				Tick();
			} finally {
				if (!(SettlementMap.Modes.Current is GameMode)) GamePointer.Release();
			}
			return SettlementMap.Modes.Current is PlacementMode;
		}

		// ---- keys on the building under the cursor ----

		// The game takes no map input while its input is locked (a tutorial step, a cutscene).
		private static bool Locked() {
			if (!Eremite.MB.InputService.IsLocked()) return false;
			UI.Controls.ControlNodes.Refuse();
			return true;
		}

		// The game's own hotkeys for a building under the mouse work only in its idle mode
		// (BuildingsInputController.ShouldIgnoreInput).
		private static bool Busy() {
			if (GameMB.ModeService.Idle.Value) return Locked();
			UI.Controls.ControlNodes.Refuse();
			return true;
		}

		// The building under the cursor, or null, saying there is none. The game's move, rotate,
		// mirror and copy keys play the failed sound over no building; its sleep key stays quiet.
		private static Building BuildingHere(bool failedSound = true) {
			var tile = SettlementMap.Cursor.Tile;
			if (tile == null) return null;
			var building = tile.VisibleBuilding;
			if (building == null) {
				if (failedSound) MapToolsRegistration.Refuse(Loc.T("maptools.building.none"));
				else MapToolsRegistration.Say(Loc.T("maptools.building.none"));
			}
			return building;
		}

		// M. BuildingsInputController.TryToMove: movable and affordable, else the failed sound;
		// then a BuildingMover, which pays, lifts the building and enters the game's moving mode.
		private static void MoveHere() {
			if (Busy()) return;
			var building = BuildingHere();
			if (building == null) return;
			var construction = GameMB.ConstructionService;
			string unmovable = MoveRefusal(building);
			if (unmovable != null) {
				MapToolsRegistration.Refuse(unmovable);
				return;
			}
			if (!construction.CanAffordMove(building)) {
				MapToolsRegistration.Refuse(Loc.T("maptools.move.cannotAfford", new { cost = MoveMode.Cost(building) }));
				return;
			}
			if (!GamePointer.Hold()) return;
			// The copy starts on the cursor, which may be any tile of the building: from its corner.
			SettlementMap.Cursor.JumpTo(building.Field, announce: false);
			GamePointer.Sync();
			try {
				new BuildingMover().MoveBuilding(building);
				Tick();
			} finally {
				if (!(SettlementMap.Modes.Current is GameMode)) GamePointer.Release();
			}
		}

		// Why the game will not move a building (ConstructionService.CanBeMoved): an effect forbids
		// moving buildings, named, or it is a kind that stays where it is. Null when it can be moved.
		private static string MoveRefusal(Building building) {
			if (GameMB.ConstructionService.CanBeMoved(building)) return null;
			var locks = GameMB.StateService.Effects.movingBuildingsLocks;
			return locks.Count > 0 ? Loc.T("common.press.blocked", new { effects = GameMB.EffectsService.GetEffectsDisplayList(locks) })
				: Loc.T("maptools.move.cannot", new { name = building.DisplayName });
		}

		/// <summary>Turn a building a quarter, with the game's sound. The mod's R is
		/// clockwise; the game's own key turns the other way unless its "reverse rotation" option is on.</summary>
		public static void RotateOnce(Building building, bool clockwise) {
			building.Rotate((building.Rotation + (clockwise ? 3 : 1)) % 4);
			Eremite.MB.SoundsManager.PlaySoundEffect(Eremite.MB.Sounds.BuildingRotated);
		}

		// R. BuildingsInputController.TryToRotate, for either direction: the game's
		// own test of the turned footprint, then BuildingMover's rotate in place (off the grid,
		// turn, back on the grid, with the move events around it).
		private static void RotateHere(bool clockwise) {
			if (Busy()) return;
			var building = BuildingHere();
			if (building == null) return;
			int rotation = (building.Rotation + (clockwise ? 3 : 1)) % 4;
			var construction = GameMB.ConstructionService as ConstructionService;
			// The turned footprint must be free: what is in the way says "blocked", as in placing.
			string refusal = construction == null || !building.BuildingModel.canRotate ? Loc.T("maptools.rotate.cannot")
				: MoveRefusal(building)
				?? (construction.IsGridEmptyToRotate(building, building.Field, rotation, building.IsMirrored) ? null : Loc.T("maptools.place.no.blocked"));
			if (refusal != null) {
				MapToolsRegistration.Refuse(refusal);
				return;
			}
			var mover = new BuildingMover();
			mover.PrepareForOperationInPlace(building);
			RotateOnce(building, clockwise);
			mover.FinishOperationInPlace(building);
			MapToolsRegistration.Say(Turned(building));
		}

		// F. BuildingsInputController.TryToMirror.
		private static void MirrorHere() {
			if (Busy()) return;
			var building = BuildingHere();
			if (building == null) return;
			var model = building.BuildingModel;
			string refusal = !model.canRotate || !model.canBeMirrored ? Loc.T("maptools.mirror.cannot")
				: MoveRefusal(building)
				?? (GameMB.ConstructionService.CanBeMirroredInPlace(building) ? null : Loc.T("maptools.place.no.blocked"));
			if (refusal != null) {
				MapToolsRegistration.Refuse(refusal);
				return;
			}
			new BuildingMover().MirrorBuildingInPlace(building);
			MapToolsRegistration.Say(Turned(building));
		}

		// C. BuildingsInputController.TryToCopy: the same building again, turned the same way.
		private static void CopyHere() {
			if (Busy()) return;
			var building = BuildingHere();
			if (building == null) return;
			var model = building.BuildingModel;
			bool unlocked = GameMB.GameContentService.IsUnlocked(model);
			if (unlocked && model.CanConstruct()) {
				GameMB.ConstructionService.RecordRotation(building);
				GameMB.ConstructionService.RecordIsMirrored(building);
				if (SettlementMap.BeginPlacement(model)) return; // the placement announces itself
			}
			Eremite.MB.SoundsManager.PlayFailedSound();
			string reason = unlocked ? model.GetConstructionBlockDesc() : Loc.T("maptools.copy.no_blueprint");
			MapToolsRegistration.Say(string.IsNullOrEmpty(reason) ? Loc.T("maptools.copy.cannot", new { name = building.DisplayName }) : reason);
		}

		// Ctrl+D. BuildingsInputController.TryToSleep: the building plays its own sound, then the
		// key its click.
		private static void SleepHere() {
			if (Busy()) return;
			var building = BuildingHere(failedSound: false);
			if (building == null) return;
			string name = building.DisplayName;
			if (!building.CanSleep()) {
				MapToolsRegistration.Refuse(Loc.T("maptools.sleep.cannot", new { name }));
				return;
			}
			if (building.IsSleeping.Value) building.WakeUp();
			else building.Sleep();
			Eremite.MB.SoundsManager.PlayButtonSound();
			MapToolsRegistration.Say(Screens.Buildings.CommonSections.SleepState(building));
		}

		private static string Turned(Building building)
			=> Footprint.EntranceSide(building) ?? Loc.T("maptools.rotate.done");

		// E: where the entrance of the building under the cursor is, from the cursor.
		private static void EntranceHere() {
			var tile = SettlementMap.Cursor.Tile;
			if (tile == null) return;
			var building = tile.VisibleBuilding;
			if (building != null) {
				MapToolsRegistration.Say(Footprint.Entrance(building, tile.Position));
				return;
			}
			var neighbour = tile.Hidden ? null : Footprint.EnteredFrom(tile.Position);
			MapToolsRegistration.Say(neighbour != null
				? Loc.T("maptools.entrance.of", new { name = neighbour.DisplayName })
				: Loc.T("maptools.building.none"));
		}

		// Delete: what a click with the game's removal tool does to the thing under it. Each
		// kind has its own handler, which asks with the game's own confirmation popup (unless the
		// building needs none), plays the game's sound and refunds as the game does.
		private static void DestroyHere() {
			if (Locked()) return;
			var tile = SettlementMap.Cursor.Tile;
			if (tile == null) return;
			if (tile.Hidden || tile.Object == null) {
				MapToolsRegistration.Say(Loc.T("maptools.destroy.nothing"));
				return;
			}
			string name = TileReadout.ObjectText(tile);
			switch (tile.Object) {
				case Building building: {
					name = building.DisplayName;
					// What the game asks of a click with its removal tool, which works in its
					// demolish mode: Building.CanBePicked's own test (no tree-marking tool, no
					// tutorial). Not CanBePicked itself: roads and fields answer no outside that mode.
					if (GameMB.ModeService.HarvestMode.Value || Eremite.MB.TutorialService.IsActive()) {
						UI.Controls.ControlNodes.Refuse();
						return;
					}
					if (!building.CanBeDestroyed()) MapToolsRegistration.Say(Loc.T("maptools.destroy.cannot", new { name }));
					// The game skips its "Are you sure?" popup while its "more" modifier (Shift) is
					// held, so Shift+Delete removes at once. DestroyBuilding plays the failed sound
					// itself when it refuses.
					building.DestroyBuilding();
					Removing(building, tile.Position, name);
					break;
				}
				// The nodes' own tests for a click (their ShouldIgnoreClick and ShouldDepleteOnPick).
				case ResourceDeposit deposit when deposit.State.isAvailable && !deposit.ShouldIgnoreClick():
					deposit.RemoveManually();
					Removing(deposit, tile.Position, name);
					break;
				case Lake lake when lake.State.isAvailable && !lake.ShouldIgnoreClick():
					lake.RemoveManually();
					Removing(lake, tile.Position, name);
					break;
				case Spring spring when spring.State.isAvailable && !spring.ShouldIgnoreClick():
					spring.RemoveManually();
					Removing(spring, tile.Position, name);
					break;
				case NaturalResource _: MapToolsRegistration.Say(Loc.T("maptools.destroy.trees")); break;
				default:
					MapToolsRegistration.Say(Loc.T("maptools.destroy.cannot", new { name }));
					break;
			}
		}
	}
}
