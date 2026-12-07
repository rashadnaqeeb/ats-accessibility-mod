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
				if (_modes.Offer(key)) return;
				handler();
			});
		}

		/// <summary>Register a key that exists only inside modes (Tab to switch between rectangle and
		/// single marking, say). It outranks every map and menu key on the same chord while a mode is
		/// active, and goes to <see cref="MapMode.OnKey"/> alone. Modes share these keys: register one
		/// per meaning ("confirm", "rotate"), not one per mode.</summary>
		public InputAction RegisterModeKey(string key, string labelKey) {
			if (_modeCategory == null) throw new InvalidOperationException("this map has no modes");
			return InputManager.Register(key, labelKey, _modeCategory.Value, () => _modes.Offer(key));
		}
	}
}
