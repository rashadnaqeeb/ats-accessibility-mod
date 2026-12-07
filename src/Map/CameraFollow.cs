using UnityEngine;

namespace ATSAccessibility.Map {
	/// <summary>
	/// Keeps a camera rig on the map cursor. The mod moves the rig itself, a little each frame,
	/// instead of using the settlement camera's own target field: the game drops that target
	/// whenever the mouse rests on a screen edge (edge scrolling), and the world map camera has no
	/// target at all. Nothing is patched, so there is nothing to undo.
	///
	/// The rig is held on the cursor's place until something else wants the camera: the map screen
	/// releases the hold (<see cref="Stop"/>) when the mouse drags the map or the game sets a
	/// target of its own, and skips frames in which the game has the camera locked (its own zoom
	/// to the capital). Holding is what keeps a pointer parked on a screen edge from scrolling the
	/// camera away.
	/// </summary>
	public sealed class CameraFollow {
		private const float SmoothTime = 0.3f;
		private const float MaxSpeed = 50f;
		private const float Near = 0.02f;

		private readonly bool _planeXZ; // settlement: the ground is X and Z. World map: X and Y.
		private Vector3 _goal;
		private Vector3 _velocity;

		public bool Active { get; private set; }

		public CameraFollow(bool planeXZ) { _planeXZ = planeXZ; }

		/// <summary>Bring the rig to a world position and hold it there. Its height (the third
		/// axis) is kept.</summary>
		public void GoTo(Vector3 worldPosition) {
			_goal = worldPosition;
			Active = true;
		}

		/// <summary>Let the camera go.</summary>
		public void Stop() {
			Active = false;
			_velocity = Vector3.zero;
		}

		/// <summary>Per frame, with the game's live camera rig (null when there is none).</summary>
		public void Tick(Transform rig) {
			if (!Active) return;
			if (rig == null) { Stop(); return; }
			Vector3 from = rig.position;
			Vector3 to = _planeXZ ? new Vector3(_goal.x, from.y, _goal.z) : new Vector3(_goal.x, _goal.y, from.z);
			if ((to - from).sqrMagnitude <= Near * Near) { _velocity = Vector3.zero; return; }
			rig.position = Vector3.SmoothDamp(from, to, ref _velocity, SmoothTime, MaxSpeed, Time.unscaledDeltaTime);
		}
	}
}
