using Eremite;
using Eremite.Buildings;
using Eremite.Services;
using UnityEngine;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// A map mode that stands for one of the game's own modes: its construction mode (placing a
	/// building, a road, a field) or its moving mode. The game holds the state and does the work;
	/// the mode gives it the cursor as its pointer (<see cref="GamePointer"/>), turns Space into
	/// its click, and says what happened.
	///
	/// Such a mode is never started for its own sake. <see cref="BuildTools"/> enters it when the
	/// game's mode turns on, whoever turned it on (the build menu's slot, a panel's Move button, a
	/// key of the mod's), and ends it when the game's mode turns off.
	/// </summary>
	internal abstract class GameMode: MapMode {
		/// <summary>True once the game has left its mode by itself.</summary>
		protected bool GameEnded { get; private set; }

		/// <summary>Whether the game's mode this stands for is on.</summary>
		public abstract bool GameOn { get; }

		/// <summary>The building that follows the pointer, not yet on the grid. Null while a road
		/// or a field is being drawn, which has none.</summary>
		protected abstract Building Ghost { get; }

		/// <summary>Every frame, whether or not the map has the keyboard: notice what the game did
		/// with the last click.</summary>
		public virtual void Watch() { }

		/// <summary>The word spoken before a tile's readout while this mode is active.</summary>
		public abstract string TilePrefix(TileInfo tile);

		/// <summary>Space (<paramref name="finish"/> false) or Enter (true).</summary>
		protected abstract void Place(bool finish);

		/// <summary>Called by <see cref="BuildTools"/> when the game's mode has turned off.</summary>
		public void EndedByGame() {
			GameEnded = true;
			SettlementMap.Modes.Leave(this);
		}

		public override void OnEnter() {
			if (!GamePointer.Hold()) throw new System.InvalidOperationException("the game's pointer is not available");
			Started();
		}

		/// <summary>The mode has the pointer: say what is being placed.</summary>
		protected abstract void Started();

		public override void OnLeave(MapModeEnd end) {
			GamePointer.Release();
			// The game's mode outlives this one only when the player pressed Escape, or something
			// went wrong here: either way the game must not be left holding a building nobody drives.
			bool cancel = SettlementMap.Loaded && GameOn;
			if (cancel) CancelGame();
			Left(end);
		}

		/// <summary>Say how the mode ended. Speech may interrupt unless the end is Dropped.</summary>
		protected abstract void Left(MapModeEnd end);

		/// <summary>The cursor moved: the pointer and the ghost go with it at once, so that what is
		/// read next is true of the new tile.</summary>
		public virtual void CursorMoved(Vector2Int tile) {
			GamePointer.Sync();
			FollowPointer();
		}

		// What the game's placing loop does each frame (Building.AdjustToPlacingInput): stand the
		// ghost on the pointer's tile when it is inside the map, and colour it by whether it fits.
		protected void FollowPointer() {
			var ghost = Ghost;
			if (ghost != null && !ghost.IsRemoved.Value) ghost.SetPointerPosition();
		}

		public override bool OnKey(string actionKey) {
			switch (actionKey) {
				case ModeKeys.Place: Place(finish: false); return true;
				case ModeKeys.Finish: Place(finish: true); return true;
				case BuildTools.Rotate: Turn(clockwise: true); return true;
				case BuildTools.RotateBack: Turn(clockwise: false); return true;
				case BuildTools.Mirror: Flip(); return true;
				case BuildTools.Entrance: {
					var ghost = Ghost;
					if (ghost == null) return false;
					MapToolsRegistration.Say(Footprint.Entrance(ghost, SettlementMap.Cursor.Position));
					return true;
				}
				case RangeGuide.ActionKey: {
					var ghost = Ghost;
					if (ghost == null) return false;
					FollowPointer();
					MapToolsRegistration.Say(RangeGuide.ForPlacement(ghost, Footprint.Check(ghost).Fits));
					return true;
				}
				// One building at a time.
				case BuildTools.Move: return true;
				default: return false;
			}
		}

		/// <summary>The ghost was turned or flipped by the player.</summary>
		protected virtual void Reshaped() { }

		private void Turn(bool clockwise) {
			var ghost = Ghost;
			if (ghost == null || !ghost.BuildingModel.canRotate) {
				MapToolsRegistration.Say(Loc.T("maptools.rotate.cannot"));
				return;
			}
			BuildTools.RotateOnce(ghost, clockwise);
			AfterReshape(ghost);
		}

		private void Flip() {
			var ghost = Ghost;
			if (ghost == null || !ghost.BuildingModel.canRotate || !ghost.BuildingModel.canBeMirrored) {
				MapToolsRegistration.Say(Loc.T("maptools.mirror.cannot"));
				return;
			}
			ghost.Mirror(); // the game's own, with its sound
			AfterReshape(ghost);
		}

		private void AfterReshape(Building ghost) {
			FollowPointer(); // the new shape may no longer be inside the map
			Reshaped();
			MapToolsRegistration.Say(Shape(ghost, withVerdict: true));
		}

		/// <summary>"entrance south, extends 1 east, 2 north, fits".</summary>
		protected static string Shape(Building ghost, bool withVerdict) {
			var parts = new System.Collections.Generic.List<string>(3);
			string side = Footprint.EntranceSide(ghost);
			if (side != null) parts.Add(side);
			parts.Add(Footprint.Extent(ghost));
			if (withVerdict) parts.Add(VerdictHere(ghost));
			return string.Join(", ", parts);
		}

		/// <summary>The verdict for the ghost on the cursor's tile, as the short word.</summary>
		protected static string VerdictHere(Building ghost) {
			var cursor = SettlementMap.Cursor.Position;
			return Footprint.Short(Footprint.CheckAt(ghost, cursor), cursor);
		}

		/// <summary>Space on the ghost: true when the game will accept it on the cursor's tile.
		/// Otherwise the reason is spoken with the game's refusal sound.</summary>
		protected static bool Accepts(Building ghost) {
			var cursor = SettlementMap.Cursor.Position;
			GamePointer.Sync();
			if (!ghost.IsRemoved.Value) ghost.SetPointerPosition();
			var verdict = ghost.Field == cursor ? Footprint.Check(ghost)
				: new Verdict { Why = Refusal.OffMap, Tile = cursor }; // the game left it where it last fitted the map
			if (verdict.Fits) return true;
			Eremite.MB.SoundsManager.PlayFailedSound();
			MapToolsRegistration.Say(Loc.T("maptools.place.refused", new { reason = Footprint.Long(verdict) }));
			return false;
		}

		/// <summary>What the game's Escape does to its mode.</summary>
		protected static void CancelGame() {
			if (GameMB.ModeService is ModeService service && service.current != null && service.current.CanBeCancelled)
				service.Back();
		}
	}
}
