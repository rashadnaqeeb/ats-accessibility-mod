using System;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Input {
	/// <summary>
	/// The keyboard, for the code outside this folder that must read a key for itself: a screen that
	/// takes raw keys (the text prompt, key capture), a step that asks whether Shift or Ctrl is held.
	/// Bound keys do not come through here: they are actions, dispatched by <see cref="InputManager"/>.
	/// With no keyboard, nothing is held and nothing is pressed.
	/// </summary>
	public static class KeyState {
		public static bool Present => Keyboard.current != null;

		public static bool Ctrl { get { var kb = Keyboard.current; return kb != null && kb.ctrlKey.isPressed; } }
		public static bool Shift { get { var kb = Keyboard.current; return kb != null && kb.shiftKey.isPressed; } }
		public static bool Alt { get { var kb = Keyboard.current; return kb != null && kb.altKey.isPressed; } }

		/// <summary>Whether the key is held down now.</summary>
		public static bool Down(Key key) {
			var kb = Keyboard.current;
			return kb != null && kb[key].isPressed;
		}

		/// <summary>Whether the key went down this frame, with any modifiers. A tap between two frames
		/// counts (<see cref="KeyTaps"/>).</summary>
		public static bool Pressed(Key key) {
			var kb = Keyboard.current;
			return kb != null && KeyTaps.Pressed(kb, key);
		}

		/// <summary>The first key that went down this frame among those <paramref name="wanted"/>
		/// accepts, with the modifiers that belong to its press.</summary>
		public static bool FirstPressed(Func<Key, bool> wanted, out Key key, out bool ctrl, out bool shift, out bool alt) {
			key = Key.None;
			ctrl = shift = alt = false;
			var kb = Keyboard.current;
			if (kb == null) return false;
			foreach (var control in kb.allKeys) {
				if (control == null || !wanted(control.keyCode) || !KeyTaps.Pressed(kb, control.keyCode)) continue;
				key = control.keyCode;
				KeyTaps.Modifiers(kb, key, out ctrl, out shift, out alt);
				return true;
			}
			return false;
		}
	}
}
