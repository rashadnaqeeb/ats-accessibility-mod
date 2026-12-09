using System;
using System.Collections.Generic;
using System.Text;
using ATSAccessibility.Input;
using ATSAccessibility.Screens;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;
using UnityEngine.InputSystem;
using Time = UnityEngine.Time;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// A line of text typed by the player for the mod itself: the scanner's search, the name of a
	/// custom category, a keyword, a text setting. The game has no field for these, so this is a
	/// small screen of the mod's own, pushed as a child of the focused screen. It edits the way
	/// the game's fields do through <see cref="UI.Controls.TextEntry"/>, and speaks the same way:
	/// a caret that Left, Right, Home and End move (the character under it is spoken), Backspace
	/// and Delete, Ctrl+V to paste, Up or Down to hear the whole text. Enter confirms, Escape
	/// cancels.
	///
	/// The mod's keys stand down while it is open, as for a key capture, and the screen reads the
	/// keyboard itself; the game's keys stay blocked.
	/// </summary>
	internal sealed class ScanPromptScreen: Screen {
		private readonly string _label;
		private readonly string _initial;
		private readonly StringBuilder _text = new StringBuilder();
		private readonly Action<string> _commit;
		private int _caret;
		private int _openFrame = -1;
		private UnityEngine.InputSystem.Key _held = UnityEngine.InputSystem.Key.None;
		private float _repeatIn;

		private ScanPromptScreen(string label, string initial, Action<string> commit) {
			_label = label;
			_initial = initial ?? "";
			_text.Append(_initial);
			_caret = _text.Length;
			_commit = commit;
		}

		/// <summary>Ask for a line of text. <paramref name="commit"/> gets it on Enter, after the
		/// prompt has closed; nothing is called on Escape.</summary>
		public static void Open(string label, string initial, Action<string> commit) {
			ScreenManager.Current?.PushChild(new ScanPromptScreen(label, initial, commit));
		}

		public override string Key => "scanner.prompt";
		public override bool IsActive() => false;      // only ever a child screen
		public override bool AllowsTypeahead => false; // the letters are the text
		public override bool TakesTypedText => true;

		public override void OnPush() {
			_openFrame = Time.frameCount;
			InputManager.SuppressInput = true;
		}

		public override void OnPop() => InputManager.SuppressInput = false;

		private void Close() => ParentScreen?.RemoveChild(this);

		// One line: the prompt's name and what has been typed. Edits are spoken by OnUpdate, so the
		// value is not a live part.
		public override void Build(GraphBuilder b) {
			b.AddItem(ControlId.Structural("scanner:prompt"), new NodeVtable {
				ControlType = ControlTypes.Text,
				Announcements = new[] {
					GraphNodes.LabelPart(() => Loc.T("common.edit.begin", new { label = _label, value = Shown(_text.ToString()) })),
				},
				ExcludeFromSearch = true,
			});
		}

		public override void OnUpdate() {
			var kb = Keyboard.current;
			string typed = TypedText.Take();
			// The key that opened the prompt may have typed something too: not part of the text.
			if (kb == null || Time.frameCount == _openFrame) return;

			if (KeyTaps.Pressed(kb, UnityEngine.InputSystem.Key.Escape)) {
				Close();
				Say(Loc.T("common.edit.cancelled", new { value = Shown(_initial) }));
				return;
			}
			if (KeyTaps.Pressed(kb, UnityEngine.InputSystem.Key.Enter) || KeyTaps.Pressed(kb, UnityEngine.InputSystem.Key.NumpadEnter)) {
				Commit();
				return;
			}
			bool ctrl = kb.ctrlKey.isPressed, alt = kb.altKey.isPressed;
			if (ctrl && !alt && KeyTaps.Pressed(kb, UnityEngine.InputSystem.Key.V)) {
				Insert(Clean(UnityEngine.GUIUtility.systemCopyBuffer));
				return;
			}
			if (Repeat(kb, UnityEngine.InputSystem.Key.Backspace)) { DeleteBefore(); return; }
			if (Repeat(kb, UnityEngine.InputSystem.Key.Delete)) { DeleteAfter(); return; }
			if (Repeat(kb, UnityEngine.InputSystem.Key.LeftArrow)) { MoveTo(_caret - 1); return; }
			if (Repeat(kb, UnityEngine.InputSystem.Key.RightArrow)) { MoveTo(_caret + 1); return; }
			if (KeyTaps.Pressed(kb, UnityEngine.InputSystem.Key.Home)) { MoveTo(0); return; }
			if (KeyTaps.Pressed(kb, UnityEngine.InputSystem.Key.End)) { MoveTo(_text.Length); return; }
			if (KeyTaps.Pressed(kb, UnityEngine.InputSystem.Key.UpArrow) || KeyTaps.Pressed(kb, UnityEngine.InputSystem.Key.DownArrow)) {
				Say(Shown(_text.ToString()));
				return;
			}

			// A chord types nothing. Ctrl and Alt together are AltGr, which does (Polish, German).
			if (typed.Length == 0 || ctrl != alt) return;
			Insert(Clean(typed));
		}

		// A key that acts again while held, at the system's key repeat.
		private bool Repeat(Keyboard kb, UnityEngine.InputSystem.Key key) {
			if (KeyTaps.Pressed(kb, key)) {
				_held = key;
				_repeatIn = OsKeyboard.InitialDelay;
				return true;
			}
			if (_held != key) return false;
			if (!kb[key].isPressed) {
				_held = UnityEngine.InputSystem.Key.None;
				return false;
			}
			_repeatIn -= Time.unscaledDeltaTime;
			if (_repeatIn > 0f) return false;
			_repeatIn = OsKeyboard.RepeatInterval;
			return true;
		}

		private void Commit() {
			string text = _text.ToString();
			Close();
			try {
				_commit?.Invoke(text);
			} catch (Exception e) {
				Main.Log?.Error("[scanner] prompt commit: " + e);
			}
		}

		private void Insert(string run) {
			if (string.IsNullOrEmpty(run)) return;
			_text.Insert(_caret, run);
			_caret += run.Length;
			Say(Spoken(run));
		}

		private void DeleteBefore() {
			if (_caret == 0) {
				Say(Shown(_text.ToString()));
				return;
			}
			string removed = _text[_caret - 1].ToString();
			_text.Remove(_caret - 1, 1);
			_caret--;
			Say(Loc.T("common.edit.deleted", new { text = Spoken(removed) }));
		}

		private void DeleteAfter() {
			if (_caret >= _text.Length) {
				Say(Loc.T("common.edit.end"));
				return;
			}
			string removed = _text[_caret].ToString();
			_text.Remove(_caret, 1);
			Say(Loc.T("common.edit.deleted", new { text = Spoken(removed) }));
		}

		// Move the caret and say the character now under it, or the end.
		private void MoveTo(int caret) {
			_caret = Math.Max(0, Math.Min(_text.Length, caret));
			Say(_caret < _text.Length ? Spoken(_text[_caret].ToString()) : Loc.T("common.edit.end"));
		}

		// One line: no control characters, so a pasted line break or tab does not get in.
		private static string Clean(string text) {
			if (string.IsNullOrEmpty(text)) return "";
			var clean = new StringBuilder(text.Length);
			foreach (char c in text)
				if (!char.IsControl(c)) clean.Append(c);
			return clean.ToString();
		}

		private static void Say(string text) => Tts.Speak(text, interrupt: true);

		private static string Shown(string text) => string.IsNullOrEmpty(text) ? Loc.T("common.value.blank") : text;

		private static string Spoken(string run) => run == " " ? Loc.T("common.edit.space") : run;
	}
}
