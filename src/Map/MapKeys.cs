using System;
using ATSAccessibility.Input;

namespace ATSAccessibility.Map {
	/// <summary>
	/// How a map's keys are registered: the cursor's own, and the tools' (scanner, bookmarks, range
	/// guide, quick readouts). Registering through here instead of <see cref="InputManager"/> directly
	/// is what lets a <see cref="MapMode"/> take a key over: each press is offered to the active mode
	/// first, by action key, and runs its own handler only if the mode passes.
	///
	/// Map keys are live while the map has the keyboard: the map screen is the focused screen and
	/// nothing in its HUD is focused. Mode keys are live only while a mode is active as well.
	/// </summary>
	public sealed class MapKeys {
		private readonly InputCategory _category;
		private readonly InputCategory? _modeCategory;
		private readonly MapModes _modes;

		/// <summary>The frame of the last map or mode key pressed.</summary>
		internal int LastPressFrame { get; private set; } = -1;

		internal MapKeys(InputCategory category, InputCategory? modeCategory, MapModes modes) {
			_category = category;
			_modeCategory = modeCategory;
			_modes = modes;
		}

		/// <summary>Register a map key. <paramref name="labelKey"/> is the string-table key of its
		/// spoken name. Add bindings on the returned action. Call from an area's RegisterInput.</summary>
		public InputAction Register(string key, string labelKey, Action handler) {
			if (handler == null) throw new ArgumentNullException(nameof(handler));
			return InputManager.Register(key, labelKey, _category, () => {
				LastPressFrame = UnityEngine.Time.frameCount;
				if (_modes.Offer(key)) return;
				handler();
			});
		}

		/// <summary>Register a key that exists only inside modes (Tab to switch between rectangle and
		/// single marking, say). It outranks every map and menu key on the same chord while a mode is
		/// active, and goes to <see cref="MapMode.OnKey"/>. Modes share these keys: register one
		/// per meaning ("confirm", "rotate"), not one per mode.
		/// <para>A mode key the active mode does not take (OnKey answers false) falls through to
		/// the map key or menu key on the same chord, so one mode's Tab does not kill Tab in the
		/// others.</para></summary>
		public InputAction RegisterModeKey(string key, string labelKey) {
			if (_modeCategory == null) throw new InvalidOperationException("this map has no modes");
			InputAction action = null;
			action = InputManager.Register(key, labelKey, _modeCategory.Value, () => {
				LastPressFrame = UnityEngine.Time.frameCount;
				if (!_modes.Offer(key)) PassDown(action);
			});
			return action;
		}

		// Run what the mode key's chord would have done with no mode key on it: the map's key on
		// that chord, else the menu's. The chord is the binding being pressed, or the first one for
		// a press that came without a key (the dev server).
		private void PassDown(InputAction modeAction) {
			InputBinding pressed = null;
			foreach (var b in modeAction.Bindings)
				if (b.Held() || b.JustPressed()) { pressed = b; break; }
			if (pressed == null && modeAction.Bindings.Count > 0) pressed = modeAction.Bindings[0];
			if (pressed == null) return;
			string chord = pressed.Chord;
			foreach (var category in new[] { _category, InputCategory.UI }) {
				foreach (var action in InputManager.Actions) {
					if (action.Category != category) continue;
					foreach (var b in action.Bindings) {
						if (b.Chord != chord) continue;
						if (category == InputCategory.UI && UI.Navigation.DispatchJustPressed(action)) return;
						action.InvokePerformed();
						return;
					}
				}
			}
		}
	}
}
