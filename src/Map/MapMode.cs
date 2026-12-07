using System;

namespace ATSAccessibility.Map {
	/// <summary>
	/// A temporary state of a map that takes over some of its keys: building placement, moving a
	/// building, drawing roads, marking trees. One mode is active at a time (<see cref="MapModes"/>).
	///
	/// While a mode is active and the map has the keyboard:
	/// - every map key is offered to <see cref="OnKey"/> first, by its action key
	///   (<see cref="MapKeys"/>); answer true to take it, false to let the map do its usual thing.
	///   So a mode can leave the arrows alone and follow the cursor, or take them over entirely.
	/// - the mode keys (<see cref="MapKeys.RegisterModeKey"/>) are live and go to OnKey only.
	/// - Escape goes to <see cref="OnCancel"/>, then ends the mode.
	///
	/// A mode never outlives its settlement: the map screen ends it when the map goes away.
	/// </summary>
	public abstract class MapMode {
		/// <summary>The mode started. Speak what the player needs to know ("Placing Woodcutters'
		/// Camp") and arm whatever the game needs.</summary>
		public virtual void OnEnter() { }

		/// <summary>The mode ended, whoever ended it. Undo everything OnEnter armed.
		/// <paramref name="end"/> says who: speech here may interrupt only when the player's own key
		/// ended the mode (every case but <see cref="MapModeEnd.Dropped"/>, which queues).</summary>
		public virtual void OnLeave(MapModeEnd end) { }

		/// <summary>A map key or mode key was pressed. True = handled here.</summary>
		public virtual bool OnKey(string actionKey) => false;

		/// <summary>Escape. Return true to stay in the mode (the mode used Escape for a step back of
		/// its own); false, the default, ends the mode.</summary>
		public virtual bool OnCancel() => false;

		/// <summary>Every frame while the map screen is the focused screen.</summary>
		public virtual void Tick() { }

		/// <summary>Polled every frame: answer false when the game has dropped the state this mode
		/// stands for (the game cancelled its own placement), and the mode ends as dropped.</summary>
		public virtual bool StillValid => true;
	}

	/// <summary>How a <see cref="MapMode"/> ended.</summary>
	public enum MapModeEnd {
		/// <summary>The mode ended itself with <see cref="MapModes.Leave()"/>: the job is done.</summary>
		Finished,
		/// <summary>The player pressed Escape.</summary>
		Cancelled,
		/// <summary>The player started another mode.</summary>
		Replaced,
		/// <summary>Not the player's doing: the game dropped the state the mode stood for, the mode
		/// failed, or the map went away.</summary>
		Dropped,
	}

	/// <summary>The one active <see cref="MapMode"/> of a map, and how a mode starts and ends.</summary>
	public sealed class MapModes {
		/// <summary>The active mode, or null.</summary>
		public MapMode Current { get; private set; }

		/// <summary>Whether a mode is active.</summary>
		public bool Active => Current != null;

		/// <summary>Start a mode. A mode already active is cancelled first.</summary>
		public void Enter(MapMode mode) {
			if (mode == null) throw new ArgumentNullException(nameof(mode));
			// A mode whose OnLeave starts another is ended in turn: the new mode is the one asked for.
			for (int i = 0; Current != null && i < 4; i++) End(MapModeEnd.Replaced);
			Current = mode;
			try {
				mode.OnEnter();
			} catch {
				// A mode that could not start is not left half-armed with the keys.
				End(MapModeEnd.Dropped);
				throw;
			}
		}

		/// <summary>End the active mode as finished. For the mode's own use ("placed, done").</summary>
		public void Leave() => End(MapModeEnd.Finished);

		/// <summary>End the active mode because the map went away or the module is reloading.</summary>
		internal void Drop() => End(MapModeEnd.Dropped);

		/// <summary>End <paramref name="mode"/> if it is the active one (a mode ending itself from a
		/// callback that may arrive after another mode replaced it).</summary>
		public void Leave(MapMode mode) {
			if (mode != null && ReferenceEquals(mode, Current)) End(MapModeEnd.Finished);
		}

		private void End(MapModeEnd end) {
			var mode = Current;
			if (mode == null) return;
			Current = null; // first: OnLeave may start another mode
			try {
				mode.OnLeave(end);
			} catch (Exception e) {
				Main.Log?.Error("[map] mode " + mode.GetType().Name + " OnLeave threw: " + e);
			}
		}

		// Escape while the map has the keyboard.
		internal void HandleCancel() {
			var mode = Current;
			if (mode == null) return;
			bool stay = false;
			try {
				stay = mode.OnCancel();
			} catch (Exception e) {
				Main.Log?.Error("[map] mode " + mode.GetType().Name + " OnCancel threw: " + e);
			}
			if (!stay && ReferenceEquals(mode, Current)) End(MapModeEnd.Cancelled);
		}

		// Offer a key to the active mode. True when it took the key.
		internal bool Offer(string actionKey) {
			var mode = Current;
			if (mode == null) return false;
			try {
				return mode.OnKey(actionKey);
			} catch (Exception e) {
				Main.Log?.Error("[map] mode " + mode.GetType().Name + " OnKey(" + actionKey + ") threw: " + e);
				return true; // the key was the mode's; do not also run the map's handler on it
			}
		}

		// Per frame, from the map screen.
		internal void Tick() {
			var mode = Current;
			if (mode == null) return;
			bool valid;
			try {
				valid = mode.StillValid;
			} catch (Exception e) {
				Main.Log?.Error("[map] mode " + mode.GetType().Name + " StillValid threw: " + e);
				valid = false;
			}
			if (!valid) { End(MapModeEnd.Dropped); return; }
			try {
				mode.Tick();
			} catch (Exception e) {
				Main.Log?.Error("[map] mode " + mode.GetType().Name + " Tick threw: " + e);
				if (ReferenceEquals(mode, Current)) End(MapModeEnd.Dropped);
			}
		}
	}
}
