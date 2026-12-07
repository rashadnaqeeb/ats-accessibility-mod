using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Input {
	/// <summary>
	/// A keyboard combo polled through Unity's Input System (the game runs with the Input System
	/// package only, so the legacy <c>UnityEngine.Input</c> class throws). Phase-agnostic: it reports
	/// JustPressed/Held/Released so the dispatcher can route each phase.
	/// </summary>
	public class KeyboardBinding: InputBinding {
		public Key Key { get; }
		public bool Ctrl { get; }
		public bool Shift { get; }
		public bool Alt { get; }

		public KeyboardBinding(Key key, bool ctrl = false, bool shift = false, bool alt = false) {
			Key = key;
			Ctrl = ctrl;
			Shift = shift;
			Alt = alt;
		}

		private static bool CtrlHeld(Keyboard kb) => kb.ctrlKey.isPressed;
		private static bool ShiftHeld(Keyboard kb) => kb.shiftKey.isPressed;
		private static bool AltHeld(Keyboard kb) => kb.altKey.isPressed;

		// Modifiers must match exactly so Ctrl+A doesn't also fire a bare-A binding.
		private bool ModifiersMatch(Keyboard kb) => Ctrl == CtrlHeld(kb) && Shift == ShiftHeld(kb) && Alt == AltHeld(kb);

		private bool Valid => Key != Key.None && Key <= Key.OEM5;

		public override bool JustPressed() {
			var kb = Keyboard.current;
			return kb != null && Valid && ModifiersMatch(kb) && kb[Key].wasPressedThisFrame;
		}

		public override bool Held() {
			var kb = Keyboard.current;
			return kb != null && Valid && ModifiersMatch(kb) && kb[Key].isPressed;
		}

		public override bool Released() {
			var kb = Keyboard.current;
			return kb != null && Valid && ModifiersMatch(kb) && kb[Key].wasReleasedThisFrame;
		}

		/// <summary>The combo as spoken: localized modifier names, then the key's name in the player's
		/// keyboard layout when the Input System knows it, else the enum name.</summary>
		public override string DisplayName {
			get {
				var parts = new List<string>(4);
				if (Ctrl) parts.Add(Loc.T("common.key.ctrl"));
				if (Shift) parts.Add(Loc.T("common.key.shift"));
				if (Alt) parts.Add(Loc.T("common.key.alt"));
				parts.Add(KeyName(Key));
				return string.Join("+", parts);
			}
		}

		/// <summary>The name of one key: from the string table when it has one, else its display name
		/// in the current keyboard layout (letters, digits, function keys), else the enum name.</summary>
		public static string KeyName(Key key) {
			// Keys that type no character are named in the string table (common.key.Enter and so on),
			// so they are spoken in the player's language whatever the keyboard layout calls them.
			string named = Localization.LocalizationManager.GetOrDefault("common", "common.key." + key, null);
			if (named != null) return named;
			try {
				var kb = Keyboard.current;
				if (kb != null && key != Key.None && key <= Key.OEM5) {
					string name = kb[key].displayName;
					if (!string.IsNullOrEmpty(name)) return name;
				}
			} catch { }
			return key.ToString();
		}

		public override string Type => "keyboard";

		// "A|ctrl,shift": the Key enum name, then a comma-list of held modifiers (omitted if none).
		public override string Serialize() {
			var mods = new List<string>();
			if (Ctrl) mods.Add("ctrl");
			if (Shift) mods.Add("shift");
			if (Alt) mods.Add("alt");
			return mods.Count == 0 ? Key.ToString() : Key + "|" + string.Join(",", mods);
		}

		public static KeyboardBinding Deserialize(string data) {
			if (string.IsNullOrEmpty(data)) return null;
			var parts = data.Split('|');
			if (!System.Enum.TryParse(parts[0], out Key key) || key == Key.None) return null;
			bool ctrl = false, shift = false, alt = false;
			if (parts.Length > 1)
				foreach (var m in parts[1].Split(','))
					switch (m) {
						case "ctrl": ctrl = true; break;
						case "shift": shift = true; break;
						case "alt": alt = true; break;
					}
			return new KeyboardBinding(key, ctrl, shift, alt);
		}
	}
}
