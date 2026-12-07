using System;
using Eremite;
using Eremite.Controller;
using UnityEngine;

namespace ATSAccessibility.Map {
	/// <summary>
	/// The world map's hex cursor: one position in the game's cube coordinates, moved by the six
	/// direction keys, by the arrows, and by the tools (the scanner). Every move reads the hex and
	/// brings the camera along. Fog does not stop the cursor; only the edge of the map does.
	///
	/// The six directions keep the names players know them by (Q north-west, E north-east, D east,
	/// C south-east, Z south-west, A west). Left and Right are west and east; Up and Down zigzag
	/// between the two upper or lower neighbours so that repeated presses run in a straight line.
	/// </summary>
	public sealed class HexCursor {
		public static readonly Vector3Int NorthWest = new Vector3Int(-1, 0, 1);
		public static readonly Vector3Int NorthEast = new Vector3Int(0, -1, 1);
		public static readonly Vector3Int East = new Vector3Int(1, -1, 0);
		public static readonly Vector3Int SouthEast = new Vector3Int(1, 0, -1);
		public static readonly Vector3Int SouthWest = new Vector3Int(0, 1, -1);
		public static readonly Vector3Int West = new Vector3Int(-1, 1, 0);

		private Vector3Int _position;
		private object _world; // the WorldController the position belongs to

		/// <summary>Raised after the cursor has moved to another hex, before the hex is read aloud.
		/// Listeners are dropped when the module reloads; subscribe at load.</summary>
		public event Action<Vector3Int> Moved;

		/// <summary>The cursor's hex. On first use on a world map it is the capital.</summary>
		public Vector3Int Position {
			get { if (HexMap.Loaded) Ensure(); return _position; }
		}

		/// <summary>The live hex under the cursor, or null off the world map.</summary>
		public HexInfo Hex => HexMap.Loaded ? HexInfo.At(Position) : null;

		private void Ensure() {
			object world = WorldController.Instance;
			if (ReferenceEquals(world, _world) && WorldMB.WorldMapService.InBounds(_position)) return;
			_world = world;
			_position = Vector3Int.zero;
		}

		/// <summary>The cursor's hex as spoken on a move. Null off the world map.</summary>
		public string Describe() => HexMap.Loaded ? HexReadout.Describe(Position) : null;

		/// <summary>Speak the cursor's hex.</summary>
		public void Announce() => Speak(Describe());

		/// <summary>Move one hex in a cube direction. At the edge of the map the cursor stays and says so.</summary>
		public void Step(Vector3Int direction) {
			if (!HexMap.Loaded) return;
			var target = Position + direction;
			if (!WorldMB.WorldMapService.InBounds(target)) {
				Speak(Loc.T("map.cursor.edge"));
				return;
			}
			Place(target);
			Announce();
		}

		/// <summary>Up or Down: the upper (or lower) right neighbour from an even row, the left one
		/// from an odd row.</summary>
		public void StepVertical(bool up) {
			if (!HexMap.Loaded) return;
			bool even = (Position.z & 1) == 0;
			Step(up ? (even ? NorthEast : NorthWest) : (even ? SouthEast : SouthWest));
		}

		/// <summary>Put the cursor on a hex (a tool). The camera follows. With
		/// <paramref name="announce"/> the hex is read as on any move. False outside the map.</summary>
		public bool JumpTo(Vector3Int position, bool announce = true) {
			if (!HexMap.Loaded || !WorldMB.WorldMapService.InBounds(position)) return false;
			Place(position);
			if (announce) Announce();
			return true;
		}

		/// <summary>Put the cursor on the capital and read it.</summary>
		public void GoHome() => JumpTo(Vector3Int.zero);

		private void Place(Vector3Int position) {
			Ensure();
			bool moved = position != _position;
			_position = position;
			// Not GetField: it throws for a hex the state has and the map has not built yet.
			if (WorldMB.WorldMapService.FieldsMap.TryGetValue(position, out var field) && field != null)
				HexMap.Camera.GoTo(field.transform.position);
			if (!moved) return;
			var listeners = Moved;
			if (listeners == null) return;
			foreach (Action<Vector3Int> listener in listeners.GetInvocationList()) {
				try {
					listener(position);
				} catch (Exception e) {
					Main.Log?.Error("[map] hex cursor listener threw: " + e);
				}
			}
		}

		private static void Speak(string text) => Tts.Speak(text, interrupt: true);

		internal void ClearListeners() => Moved = null;
	}
}
