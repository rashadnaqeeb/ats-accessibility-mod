using System;
using Eremite;
using Eremite.Controller;
using UnityEngine;

namespace ATSAccessibility.Map {
	/// <summary>
	/// The settlement map's tile cursor: one position on the game's field grid, moved by the arrows
	/// and by the tools (scanner, bookmarks, jump to an event). Every move reads the tile aloud and
	/// brings the camera along; an arrow also plays the footstep sound of the tile it lands on.
	///
	/// The position is the mod's own state and belongs to one loaded settlement: a new settlement
	/// starts with the cursor on the main hearth. Everything else is read from the game at the
	/// moment of use.
	///
	/// Up is +y, right is +x, in the game's field coordinates (world x and z). The camera's
	/// rotation is not compensated: the grid is the frame of reference.
	/// </summary>
	public sealed class TileCursor {
		private Vector2Int _position;
		private object _settlement; // the GameController the position belongs to

		/// <summary>Raised after the cursor has moved to another tile, by any means, before the tile
		/// is read aloud. For modes and tools that follow the cursor (a placement ghost). Listeners
		/// are dropped when the module reloads; subscribe at load.</summary>
		public event Action<Vector2Int> Moved;

		/// <summary>The cursor's tile. On first use in a settlement it is the main hearth.</summary>
		public Vector2Int Position {
			get { if (SettlementMap.Loaded) Ensure(); return _position; }
		}

		/// <summary>The live tile under the cursor, or null with no settlement.</summary>
		public TileInfo Tile => SettlementMap.Loaded ? TileInfo.At(Position) : null;

		// A cursor carried over from another settlement, or never placed, starts on the hearth.
		private void Ensure() {
			object settlement = GameController.Instance;
			if (ReferenceEquals(settlement, _settlement) && GameMB.MapService.InBounds(_position)) return;
			_settlement = settlement;
			_position = Home();
		}

		/// <summary>The main hearth's tile (its origin corner), the zero point of the spoken
		/// coordinates. The middle of the map when the settlement has no hearth.</summary>
		public static Vector2Int Home() {
			if (!SettlementMap.Loaded) return default(Vector2Int);
			// Not GetMainHearth: it throws on a map with no hearth yet.
			foreach (var hearth in GameMB.BuildingsService.Hearths.Values)
				if (hearth != null) return hearth.Field;
			var fields = GameMB.MapService.Fields;
			return new Vector2Int(fields.width / 2, fields.height / 2);
		}

		/// <summary>The coordinates of a tile as spoken: relative to the main hearth, x then y.</summary>
		public string CoordinatesOf(Vector2Int position) {
			if (!SettlementMap.Loaded) return null;
			var home = Home();
			return Loc.T("map.cursor.coordinates", new { x = position.x - home.x, y = position.y - home.y });
		}

		/// <summary>The cursor's tile as spoken on a move: the readout with every piece.</summary>
		public string Describe() => SettlementMap.Loaded ? TileReadout.Describe(Position) : null;

		/// <summary>Speak the cursor's tile.</summary>
		public void Announce() => Speak(Describe());

		/// <summary>Move one tile (an arrow key). At the edge of the map the cursor stays and says so.</summary>
		public void Step(Vector2Int delta) {
			if (!SettlementMap.Loaded) return;
			var target = Position + delta;
			if (!GameMB.MapService.InBounds(target)) {
				Footsteps.Footsteps.Edge();
				Speak(Loc.T("map.cursor.edge"));
				return;
			}
			Place(target);
			Footsteps.Footsteps.Step(TileInfo.At(target));
			Announce();
		}

		/// <summary>Move in a direction to the first tile that reads differently from this one
		/// (Ctrl+arrow), saying how many tiles that was. Villagers and other passing things are left
		/// out of the comparison. With no change before the edge of the map, the cursor stays.</summary>
		public void Skip(Vector2Int delta) {
			if (!SettlementMap.Loaded) return;
			var map = GameMB.MapService;
			string here = TileReadout.Describe(Position, includeTransient: false);
			var probe = Position;
			int count = 0;
			while (true) {
				probe += delta;
				count++;
				if (!map.InBounds(probe)) {
					Footsteps.Footsteps.Edge();
					Speak(Loc.T("map.cursor.skip.none"));
					return;
				}
				if (TileReadout.Describe(probe, includeTransient: false) != here) break;
			}
			Place(probe);
			Footsteps.Footsteps.Step(TileInfo.At(probe));
			Speak(Localization.Plurals.Text("map.cursor.skip.tiles", count, new { count, tile = Describe() }));
		}

		/// <summary>Put the cursor on a tile (a tool: the scanner, a bookmark, an event's place).
		/// The camera follows. With <paramref name="announce"/> the tile is read as on any move;
		/// without, the caller speaks. False when the tile is outside the map.</summary>
		public bool JumpTo(Vector2Int position, bool announce = true) {
			if (!SettlementMap.Loaded || !GameMB.MapService.InBounds(position)) return false;
			Place(position);
			if (announce) Announce();
			return true;
		}

		private void Place(Vector2Int position) {
			Ensure();
			bool moved = position != _position;
			_position = position;
			// The game's own camera target (set by its "show on map" controls) would pull the camera
			// back every frame. Moving the cursor drops it, as a camera key does.
			var controller = GameController.Instance;
			if (controller != null && controller.CameraController != null) controller.CameraController.target = null;
			SettlementMap.Camera.GoTo(position.ToWorldCenter());
			if (!moved) return;
			var listeners = Moved;
			if (listeners == null) return;
			foreach (Action<Vector2Int> listener in listeners.GetInvocationList()) {
				try {
					listener(position);
				} catch (Exception e) {
					Main.Log?.Error("[map] cursor listener threw: " + e);
				}
			}
		}

		private static void Speak(string text) => Tts.Speak(text, interrupt: true);

		internal void ClearListeners() => Moved = null;
	}
}
