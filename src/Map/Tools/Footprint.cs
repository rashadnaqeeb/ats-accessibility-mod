using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Model;
using Eremite.Services;
using Eremite.View;
using UnityEngine;

namespace ATSAccessibility.Map.Tools {
	/// <summary>Why the game would refuse a building where it stands.</summary>
	internal enum Refusal {
		None,
		OffMap,
		Occupied,
		Fog,
		Ground,
		NeedsOre,
		NeedsSpring,
		NearHearth,
		Other,
	}

	/// <summary>The game's answer for one building on one spot, and the reason for a refusal.</summary>
	internal struct Verdict {
		public bool Fits;
		public Refusal Why;
	}

	/// <summary>
	/// What the mod says about a building that is being placed or moved: whether the game accepts
	/// it where it stands, why not, how far it reaches from the cursor, and where its entrance is.
	///
	/// Whether it fits is the game's own answer (<c>Building.CanBePlaced</c>). The reason is found
	/// by asking the questions of <c>MapService.IsGridCheckPassed</c> of each tile, because the
	/// game answers only yes or no. Fog is asked about first: what stands in an undiscovered glade
	/// is already on the grid, and the player must not hear its name.
	/// </summary>
	internal static class Footprint {
		/// <summary>The tile to put the cursor on to reach a building from a tile: its corner, the
		/// tile the game places it by, which jumps have always landed on. A building of irregular
		/// shape that is turned (a Leatherworker, a Shelter) can leave that corner empty; then its
		/// own tile nearest the one given.</summary>
		public static Vector2Int Landing(Building building, Vector2Int from) {
			var origin = building.Field;
			IMapObject shape = building;
			if (!shape.HasUnregularGrid() || shape.BlocksField(0, 0, building.Rotation, building.IsMirrored)) return origin;
			var size = building.Size;
			var best = origin;
			int bestDistance = int.MaxValue;
			for (int i = 0; i < size.x; i++) {
				for (int j = 0; j < size.y; j++) {
					if (!shape.BlocksField(i, j, building.Rotation, building.IsMirrored)) continue;
					var tile = new Vector2Int(origin.x + i, origin.y + j);
					int distance = Mathf.Abs(tile.x - from.x) + Mathf.Abs(tile.y - from.y);
					if (distance >= bestDistance) continue;
					bestDistance = distance;
					best = tile;
				}
			}
			return best;
		}

		/// <summary>The same, from where the map's cursor is.</summary>
		public static Vector2Int Landing(Building building) {
			var cursor = SettlementMap.Cursor;
			return Landing(building, cursor != null ? cursor.Position : building.Field);
		}

		/// <summary>A place kept as a building's corner (an event's), moved onto the building when
		/// the corner is not part of it.</summary>
		public static Vector2Int Landing(Vector2Int place, Vector2Int from) {
			if (GameMB.MapService.GetObjectOn(place) is Building) return place;
			foreach (var building in GameMB.BuildingsService.Buildings.Values)
				if (building != null && !building.Destroyed && building.Field == place) return Landing(building, from);
			return place;
		}

		/// <summary>The game's answer for the building where it stands now.</summary>
		public static Verdict Check(Building ghost) {
			var origin = ghost.Field;
			if (!GameMB.ConstructionService.InBounds(ghost, origin))
				return new Verdict { Why = Refusal.OffMap };
			if (ghost.CanBePlaced()) return new Verdict { Fits = true };

			var map = GameMB.MapService;
			var size = ghost.Size;
			IMapObject shape = ghost;
			var found = new Verdict { Why = Refusal.Other };
			int rank = int.MaxValue;
			for (int i = 0; i < size.x; i++) {
				for (int j = 0; j < size.y; j++) {
					if (!shape.BlocksField(i, j, ghost.Rotation, ghost.IsMirrored)) continue;
					var field = map.GetField(origin.x + i, origin.y + j);
					Refusal why;
					if (GameMB.GladesService.IsGlade(field.Pos)) {
						why = Refusal.Fog;
					} else if (!map.IsFieldEmpty(field.Pos)) {
						why = Refusal.Occupied;
					} else if (!ghost.CanBePlacedOn(field)) {
						why = SelfRefusal(ghost, field);
					} else continue;
					// Something in the way is the most useful thing to hear, then fog, then the rest.
					int r = why == Refusal.Occupied ? 0 : why == Refusal.Fog ? 1 : 2;
					if (r >= rank) continue;
					rank = r;
					found = new Verdict { Why = why };
				}
			}
			return found;
		}

		/// <summary>The game's answer for the building on another tile. The building is stood there
		/// for the length of the question, because some kinds judge a spot by their own position (a
		/// mine by the ore under it, a hearth by the hearths around it).</summary>
		public static Verdict CheckAt(Building ghost, Vector2Int tile) {
			if (ghost.Field == tile) return Check(ghost);
			if (!GameMB.ConstructionService.InBounds(ghost, tile))
				return new Verdict { Why = Refusal.OffMap };
			var back = ghost.BuildingState.position;
			ghost.SetPosition(tile.ToWorld());
			try {
				return Check(ghost);
			} finally {
				ghost.SetPosition(back);
			}
		}

		/// <summary>For a mine or a geyser pump: the nearest corner tile from which the game would
		/// take it, trying every spot that puts it on ore it can mine or over a free geyser. False
		/// for other buildings or when there is none.</summary>
		public static bool NearestFit(Building ghost, Vector2Int from, out Vector2Int found) {
			found = from;
			var size = ghost.Size;
			var corners = new HashSet<Vector2Int>();
			switch (ghost) {
				case Mine mine:
					foreach (var ore in GameMB.OreService.Ore.Values)
						if (ore != null && mine.CanGather(ore.Model))
							AddCorners(corners, ore.Field, Vector2Int.one, size);
					break;
				case Extractor _: {
					var springs = GameMB.SpringsService;
					foreach (var spring in springs.Springs.Values)
						if (spring != null && spring.State.isAvailable && spring.State.extractor == 0)
							AddCorners(corners, spring.Field, spring.Size, size);
					break;
				}
				default: return false;
			}
			var order = new List<Vector2Int>(corners);
			order.Sort((a, b) => (a - from).sqrMagnitude.CompareTo((b - from).sqrMagnitude));
			foreach (var corner in order) {
				if (!CheckAt(ghost, corner).Fits) continue;
				found = corner;
				return true;
			}
			return false;
		}

		// Every corner that makes a building of the given size overlap the object.
		private static void AddCorners(HashSet<Vector2Int> corners, Vector2Int field, Vector2Int objectSize, Vector2Int size) {
			for (int x = field.x - size.x + 1; x < field.x + objectSize.x; x++)
				for (int y = field.y - size.y + 1; y < field.y + objectSize.y; y++)
					corners.Add(new Vector2Int(x, y));
		}

		// A tile the building itself turns down (Building.CanBePlacedOn and its overrides).
		private static Refusal SelfRefusal(Building ghost, Field field) {
			if (!ghost.BuildingModel.allowedTerrains.Contains(field.Type)) return Refusal.Ground;
			switch (ghost) {
				case Mine _: return Refusal.NeedsOre;
				case Extractor _: return Refusal.NeedsSpring;
				case Hearth _: return Refusal.NearHearth;
				default: return Refusal.Other;
			}
		}

		/// <summary>The verdict as the word spoken before a tile's readout while the cursor moves:
		/// null when the building fits. What is in the way is not named.</summary>
		public static string Reason(Verdict verdict) {
			if (verdict.Fits) return null;
			switch (verdict.Why) {
				case Refusal.OffMap: return Loc.T("maptools.place.no.offmap");
				case Refusal.Occupied:
				case Refusal.Fog: return Loc.T("maptools.place.no.blocked");
				case Refusal.Ground: return Loc.T("maptools.place.no.ground");
				case Refusal.NeedsOre: return Loc.T("maptools.place.no.ore");
				case Refusal.NeedsSpring: return Loc.T("maptools.place.no.spring");
				case Refusal.NearHearth: return Loc.T("maptools.place.no.hearth");
				default: return Loc.T("maptools.place.no.other");
			}
		}

		/// <summary>How far the building reaches from the cursor's tile, which is its south-west
		/// corner: "extends 1 east, 2 north", or "1 tile".</summary>
		public static string Extent(Building building) {
			var size = building.Size;
			int east = size.x - 1, north = size.y - 1;
			if (east <= 0 && north <= 0) return Loc.T("maptools.extent.one");
			var parts = new List<string>(2);
			if (east > 0) parts.Add(Loc.T("maptools.extent.east", new { count = east }));
			if (north > 0) parts.Add(Loc.T("maptools.extent.north", new { count = north }));
			return Loc.T("maptools.extent", new { parts = string.Join(", ", parts) });
		}

		// ---- the entrance ----

		/// <summary>The tile workers stand on to enter the building, and the side of the building
		/// it lies on (n, e, s, w). False for a building that shows no entrance.</summary>
		public static bool Approach(Building building, out Vector2Int tile, out string side) {
			tile = default(Vector2Int);
			side = null;
			// The game's own test for drawing the entrance marker.
			if (building == null || !building.ShouldShowEntrance || building.entrance == null) return false;
			// The entrance marker is a point inside the building, on the tile behind the door, and
			// its forward axis points into the building (measured in the game: rotation 0 south,
			// 1 east, 2 north, 3 west). TransformVector, not the transform's rotation, so that a
			// mirrored building (a negative scale above the marker) still answers truly.
			Vector3 inward = building.entrance.TransformVector(Vector3.forward);
			Vector2Int step;
			if (Mathf.Abs(inward.z) >= Mathf.Abs(inward.x)) {
				if (inward.z > 0f) { side = "s"; step = Vector2Int.down; } else { side = "n"; step = Vector2Int.up; }
			} else {
				if (inward.x > 0f) { side = "w"; step = Vector2Int.left; } else { side = "e"; step = Vector2Int.right; }
			}
			Vector3 at = building.Entrance;
			var origin = building.Field;
			var size = building.Size;
			tile = new Vector2Int(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z));
			// Out through the door to the first tile that is not the building's own.
			for (int i = 0; i < size.x + size.y && Inside(tile, origin, size); i++) tile += step;
			return true;
		}

		private static bool Inside(Vector2Int tile, Vector2Int origin, Vector2Int size)
			=> tile.x >= origin.x && tile.x < origin.x + size.x && tile.y >= origin.y && tile.y < origin.y + size.y;

		/// <summary>Where the entrance is, from a tile: "Entrance 1e, 2s, faces south".</summary>
		public static string Entrance(Building building, Vector2Int from) {
			if (!Approach(building, out var tile, out string side)) return Loc.T("maptools.entrance.none");
			if (tile == from) return Loc.T("maptools.entrance.here", new { side = Way.Side(side) });
			return Loc.T("maptools.entrance", new { way = Way.Between(from, tile), side = Way.Side(side) });
		}

		/// <summary>"entrance south", or null for a building that shows none.</summary>
		public static string EntranceSide(Building building)
			=> Approach(building, out _, out string side) ? Loc.T("maptools.entrance.side", new { side = Way.Side(side) }) : null;

		/// <summary>The building whose entrance tile this is, or null.</summary>
		public static Building EnteredFrom(Vector2Int tile) {
			var map = GameMB.MapService;
			foreach (var step in new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left }) {
				var next = tile + step;
				if (!map.InBounds(next)) continue;
				if (map.GetObjectOn(next) is Building neighbour && Approach(neighbour, out var approach, out _) && approach == tile)
					return neighbour;
			}
			return null;
		}
	}
}
