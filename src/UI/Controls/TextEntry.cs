using System;
using ATSAccessibility.Input;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ATSAccessibility.UI.Controls {
	/// <summary>
	/// Typing into one of the game's own text fields. The field gets the real keyboard focus, so
	/// every key (letters, the caret keys, selection, the clipboard, Enter, Escape) is handled by
	/// the game's field exactly as for a sighted player, and the game's own listeners decide what
	/// the text does. The mod's keys stand down for the whole edit and the mod only speaks: the
	/// field's name and text when the edit starts, each change as it is typed, the character under
	/// the caret when it moves, and the result when the edit ends.
	///
	/// An edit ends when the field lets go of the focus: Enter confirms, Escape puts the old text
	/// back. Nothing here interprets those keys. A field of several lines takes Enter as a new
	/// line and so has no key that confirms; for the length of the edit such a field is told not
	/// to put the old text back, and Escape ends the edit keeping what was typed.
	///
	/// The field is given the focus only once the key that started the edit is released, and the
	/// mod's keys come back only once the key that ended it is released, so neither key is read
	/// twice.
	///
	/// A game field that takes the focus by itself while a mod screen has the keyboard (the game's
	/// "auto focus text boxes" option does that when some popups open) is put down again: the
	/// player would otherwise be typing into a search box without knowing it. Starting an edit is
	/// always the player's own Enter on the field.
	/// </summary>
	public static class TextEntry {
		private enum Phase { Idle, Waiting, Editing, Ending }

		private static Phase _phase;
		private static TMP_InputField _field;
		private static string _last;
		private static int _caret;
		private static int _focusFrame;
		private static bool _multiline;
		private static bool _settled;
		private static string _echoed; // the run last spoken as typed
		private static bool _restoreOnEscape;

		/// <summary>True from the Enter that starts an edit until the keys are back with the mod.</summary>
		public static bool Active => _phase != Phase.Idle;

		/// <summary>Start editing a field. <paramref name="label"/> is its spoken name. Returns false
		/// when the field cannot be used.</summary>
		public static bool Begin(TMP_InputField field, Func<string> label) {
			if (Active) return false;
			if (!Press.CanPress(field)) return false;
			_field = field;
			_phase = Phase.Waiting;
			InputManager.SuppressInput = true;
			_multiline = field.lineType == TMP_InputField.LineType.MultiLineNewline;
			string name = null;
			try { name = label?.Invoke(); } catch (Exception e) { Main.Log?.Error("[text] label threw: " + e.Message); }
			Tts.Speak(Loc.T(_multiline ? "common.edit.begin_lines" : "common.edit.begin", new {
				label = name ?? "", value = Shown(field.text), escape = Input.KeyboardBinding.KeyName(UnityEngine.InputSystem.Key.Escape),
			}), interrupt: true);
			return true;
		}

		/// <summary>Per frame, from the screen manager's tick.</summary>
		public static void Tick() {
			switch (_phase) {
				case Phase.Idle:
					PutDownStrayFocus();
					break;
				case Phase.Waiting:
					if (_field == null || !Press.CanPress(_field)) { Finish(); break; }
					if (KeysDown()) break;
					_restoreOnEscape = _field.restoreOriginalTextOnEscape;
					if (_multiline) _field.restoreOriginalTextOnEscape = false;
					_field.Select();
					_field.ActivateInputField();
					_field.MoveTextEnd(false);
					_last = _field.text;
					_caret = _last.Length;
					_focusFrame = UnityEngine.Time.frameCount;
					_settled = false;
					_echoed = null;
					_phase = Phase.Editing;
					break;
				case Phase.Editing:
					if (_field == null) { Finish(); break; }
					// The field takes the focus in its own late update, so give it two frames.
					if (!_field.isFocused) {
						if (_settled || UnityEngine.Time.frameCount - _focusFrame >= 2) End();
						break;
					}
					if (!_settled) {
						// The field has just taken the focus, and with it selected all its text. Put
						// the caret at the end instead, so typing adds to what was read out, and
						// start echoing from here.
						_settled = true;
						_field.MoveTextEnd(false);
						_last = _field.text ?? "";
						_caret = _field.caretPosition;
						break;
					}
					Echo();
					break;
				case Phase.Ending:
					if (!KeysDown()) Finish();
					break;
			}
		}

		// Speak what changed since last frame: the typed run, the deleted run, or, when only the
		// caret moved, the character now under it.
		private static void Echo() {
			string now = _field.text ?? "";
			int caret = _field.caretPosition;
			if (now != _last) {
				int prefix = 0;
				int max = Math.Min(now.Length, _last.Length);
				while (prefix < max && now[prefix] == _last[prefix]) prefix++;
				int suffix = 0;
				while (suffix < max - prefix && now[now.Length - 1 - suffix] == _last[_last.Length - 1 - suffix]) suffix++;
				string added = now.Substring(prefix, now.Length - prefix - suffix);
				string removed = _last.Substring(prefix, _last.Length - prefix - suffix);
				_echoed = added.Length > 0 ? added : null;
				if (added.Length > 0) Tts.Speak(Spoken(added), interrupt: true);
				else if (removed.Length > 0) Tts.Speak(Loc.T("common.edit.deleted", new { text = Spoken(removed) }), interrupt: true);
				_last = now;
				_caret = caret;
				return;
			}
			if (caret != _caret) {
				_caret = caret;
				Tts.Speak(caret >= 0 && caret < now.Length ? Spoken(now[caret].ToString()) : Loc.T("common.edit.end"), interrupt: true);
			}
		}

		// The field let go: say how it ended and what it now holds (the game may have changed the
		// text in its end-of-edit listener: an empty town name becomes a random one).
		private static void End() {
			string value = Shown(_field.text);
			bool cancelled = _field.wasCanceled && !_multiline;
			// What was typed has just been echoed: when the whole text is that last echo (a number
			// typed in one go), confirming does not say it a second time.
			if (cancelled) Tts.Speak(Loc.T("common.edit.cancelled", new { value }), interrupt: true);
			else if (_field.text != _echoed) Tts.Speak(value, interrupt: true);
			_field.restoreOriginalTextOnEscape = _restoreOnEscape;
			_phase = Phase.Ending;
		}

		private static void Finish() {
			_phase = Phase.Idle;
			_field = null;
			_last = null;
			InputManager.SuppressInput = false;
		}

		/// <summary>Drop any edit and give the keys back (module unload).</summary>
		public static void Reset() {
			if (_phase == Phase.Editing && _field != null) {
				_field.restoreOriginalTextOnEscape = _restoreOnEscape;
				try { _field.DeactivateInputField(); } catch (Exception e) { Main.Log?.Error("[text] deactivate threw: " + e.Message); }
			}
			Finish();
		}

		private static void PutDownStrayFocus() {
			if (!FocusMode.Blocking || !GameState.TypingInField) return;
			var eventSystem = EventSystem.current;
			var field = eventSystem.currentSelectedGameObject.GetComponent<TMP_InputField>();
			field.DeactivateInputField();
			eventSystem.SetSelectedGameObject(null);
		}

		// Enter starts and ends an edit, Escape ends one: both must be up before the next reader
		// of the keyboard takes over.
		private static bool KeysDown() {
			var keyboard = Keyboard.current;
			return keyboard != null && (keyboard.enterKey.isPressed || keyboard.numpadEnterKey.isPressed || keyboard.escapeKey.isPressed);
		}

		private static string Shown(string text) => string.IsNullOrEmpty(text) ? Loc.T("common.value.blank") : text;

		private static string Spoken(string run) => run == " " ? Loc.T("common.edit.space") : run;
	}
}
