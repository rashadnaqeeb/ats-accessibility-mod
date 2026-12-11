using System.Collections.Generic;
using System.Globalization;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Input {
	/// <summary>
	/// A keyboard combo polled through Unity's Input System (the game runs with the Input System
	/// package only, so the legacy <c>UnityEngine.Input</c> class throws).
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
			return kb != null && Valid && KeyTaps.Pressed(kb, Key, Ctrl, Shift, Alt);
		}

		public override bool Held() {
			var kb = Keyboard.current;
			return kb != null && Valid && kb[Key].isPressed && ModifiersMatch(kb);
		}

		/// <summary>The combo as spoken: localized modifier names, then the key's name in the player's
		/// keyboard layout when the Input System knows it, else the enum name.</summary>
		public override string DisplayName => Named(KeyName(Key));

		/// <summary>This combo's modifiers with another name in the key's place ("Ctrl+arrow keys").</summary>
		public string Named(string key) {
			var parts = new List<string>(4);
			if (Ctrl) parts.Add(Loc.T("common.key.ctrl"));
			if (Shift) parts.Add(Loc.T("common.key.shift"));
			if (Alt) parts.Add(Loc.T("common.key.alt"));
			parts.Add(key);
			return string.Join("+", parts);
		}

		/// <summary>The name of one key: from the string table when it has one, else by what it types
		/// in the current keyboard layout, else the enum name. A <see cref="Key"/> is a place on a US
		/// keyboard, so a punctuation key is named by the character the layout has there (Key.Minus
		/// is the sharp s on a German keyboard). A key of the digit row is its digit in every
		/// layout, also where the digit needs Shift.</summary>
		public static string KeyName(Key key) {
			// Keys that type no character are named in the string table (common.key.Enter and so on),
			// so they are spoken in the player's language whatever the keyboard layout calls them.
			string named = Localization.LocalizationManager.GetOrDefault("common", "common.key." + key, null);
			if (named != null) return named;
			if (key >= Key.Digit1 && key <= Key.Digit0) return key == Key.Digit0 ? "0" : (key - Key.Digit1 + 1).ToString();
			try {
				var kb = Keyboard.current;
				if (kb != null && key != Key.None && key <= Key.OEM5) {
					string name = kb[key].displayName;
					if (Sayable(name)) return name.Length == 1 ? SignName(name[0]) ?? name : name;
				}
			} catch {
				// A key this keyboard lacks has no layout name: the US name below is said instead.
			}
			return UsSigns.TryGetValue(key, out char sign) ? SignName(sign) : key.ToString();
		}

		// Whether a voice can say what the layout calls a key. A Thai layout has lone tone marks on
		// some letter keys, which are silent; such a key goes by its US name.
		private static bool Sayable(string name) {
			if (string.IsNullOrWhiteSpace(name)) return false;
			foreach (char c in name) {
				var category = char.GetUnicodeCategory(c);
				if (category != UnicodeCategory.NonSpacingMark && category != UnicodeCategory.SpacingCombiningMark
					&& category != UnicodeCategory.EnclosingMark && !char.IsWhiteSpace(c)) return true;
			}
			return false;
		}

		// What the punctuation keys type on a US keyboard, for when the layout cannot tell.
		private static readonly Dictionary<Key, char> UsSigns = new Dictionary<Key, char> {
			{ Key.Minus, '-' }, { Key.Equals, '=' }, { Key.Comma, ',' }, { Key.Period, '.' }, { Key.Slash, '/' }, { Key.Backslash, '\\' },
			{ Key.Semicolon, ';' }, { Key.Quote, '\'' }, { Key.Backquote, '`' }, { Key.LeftBracket, '[' }, { Key.RightBracket, ']' },
		};

		private static readonly Dictionary<char, string> Signs = new Dictionary<char, string> {
			{ '-', "Minus" }, { '=', "Equals" }, { ',', "Comma" }, { '.', "Period" }, { '/', "Slash" }, { '\\', "Backslash" },
			{ ';', "Semicolon" }, { '\'', "Apostrophe" }, { '`', "Grave" }, { '[', "LeftBracket" }, { ']', "RightBracket" },
			{ '+', "Plus" }, { '*', "Asterisk" }, { '#', "Hash" }, { '<', "Less" }, { '>', "Greater" }, { '^', "Caret" },
			{ '\u00b4', "Acute" }, { '\u00a8', "Diaeresis" }, { '~', "Tilde" }, { ':', "Colon" }, { '@', "At" },
			{ '"', "DoubleQuote" }, { '!', "Exclamation" }, { '$', "Dollar" }, { '_', "Underscore" }, { '\u00a5', "Yen" },
			{ '(', "LeftParenthesis" }, { ')', "RightParenthesis" }, { '\u00b2', "SuperscriptTwo" },
			{ '\u00a7', "Section" }, { '\u00ba', "MasculineOrdinal" }, { '\u00a1', "InvertedExclamation" },
		};

		// A punctuation character as a word, which a screen reader might not say. Null for any other.
		// loc-used: common.sign.*
		private static string SignName(char c) => Signs.TryGetValue(c, out string name) ? Loc.T("common.sign." + name) : null;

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
