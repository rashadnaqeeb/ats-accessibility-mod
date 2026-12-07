using UnityEngine;

namespace ATSAccessibility.Map {
	/// <summary>
	/// Glides a camera rig to the map cursor. The mod moves the rig itself, a little each frame,
	/// instead of using the settlement camera's own target field: the game drops that target on any
	/// camera key and whenever the mouse rests on a screen edge (edge scrolling), and the world map
	/// camera has no target at all. Nothing is patched, so there is nothing to undo.
	///
	/// The glide ends on arrival, or after a few seconds when the game's camera bounds keep the rig
	/// from getting there (a cursor on the rim of the map).
	/// </summary>
	public sealed class CameraFollow {
		private const float SmoothTime = 0.3f;
		private const float MaxSpeed = 50f;
		private const float Arrived = 0.02f;
		private const float GiveUpAfter = 3f;

		private readonly bool _planeXZ; // settlement: the ground is X and Z. World map: X and Y.
		private Vector3 _goal;
		private Vector3 _velocity;
		private float _since;
		private bool _active;

		public CameraFollow(bool planeXZ) { _planeXZ = planeXZ; }

		/// <summary>Start gliding toward a world position. The rig's height (its third axis) is kept.</summary>
		public void GoTo(Vector3 worldPosition) {
			_goal = worldPosition;
			_since = Time.unscaledTime;
			_active = true;
		}

		public void Stop() {
			_active = false;
			_velocity = Vector3.zero;
		}

		/// <summary>Per frame, with the game's live camera rig (null when there is none).</summary>
		public void Tick(Transform rig) {
			if (!_active) return;
			if (rig == null || Time.unscaledTime - _since > GiveUpAfter) { Stop(); return; }
			Vector3 from = rig.position;
			Vector3 to = _planeXZ ? new Vector3(_goal.x, from.y, _goal.z) : new Vector3(_goal.x, _goal.y, from.z);
			if ((to - from).sqrMagnitude <= Arrived * Arrived) { Stop(); return; }
			rig.position = Vector3.SmoothDamp(from, to, ref _velocity, SmoothTime, MaxSpeed, Time.unscaledDeltaTime);
		}
	}
}
