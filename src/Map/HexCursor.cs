using System;
using Eremite;
using Eremite.Controller;
using UnityEngine;

namespace ATSAccessibility.Map {
	/// <summary>
	/// The world map's hex cursor: one position in the game's cube coordinates, moved by the six
	/// direction keys and by the tools (the scanner). Every move reads the hex and brings the
	/// camera along. Fog does not stop the cursor; only the edge of the map does.
	///
	/// The grid is flat-topped, so the six steps are north, north-east, south-east, south,
	/// south-west and north-west (<see cref="HexGeometry"/>). The arrow keys do not move it.
	/// </summary>
	public sealed class HexCursor {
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

		/// <summary>Move one hex in one of the six directions (<see cref="HexMath.N"/> and the rest).
		/// At the edge of the map the cursor stays and says so.</summary>
		public void Step(int direction) {
			if (!HexMap.Loaded) return;
			var target = HexGeometry.Neighbour(Position, direction);
			if (!WorldMB.WorldMapService.InBounds(target)) {
				Speak(Loc.T("map.cursor.edge"));
				return;
			}
			Place(target);
			Announce();
		}

		/// <summary>K: where the cursor is. With coordinate reading on, the hex's coordinates;
		/// otherwise the way from here to the capital ("3se, 1n"), or "here" on the capital.</summary>
		public void AnnouncePosition() {
			if (!HexMap.Loaded) return;
			if (MapSettings.Coordinates) { Speak(HexGeometry.Coordinates(Position)); return; }
			string home = HexGeometry.Path(Position, Vector3Int.zero);
			Speak(string.IsNullOrEmpty(home) ? Loc.T("map.hex.here") : home);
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
