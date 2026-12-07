using System;
using System.Collections.Generic;
using System.Text;
using ATSAccessibility.Input;
using ATSAccessibility.Screens;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;
using Time = UnityEngine.Time;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// A line of text typed by the player for the mod itself: the scanner's search, the name of a
	/// custom category, a keyword. The game has no field for these, so this is a small screen of the
	/// mod's own, pushed as a child of the focused screen. It has the keyboard while open: letters
	/// are typed (each is spoken), Backspace deletes, Enter confirms, Escape cancels.
	/// </summary>
	internal sealed class ScanPromptScreen: Screen {
		private readonly string _label;
		private readonly StringBuilder _text = new StringBuilder();
		private readonly Action<string> _commit;
		private int _openFrame = -1;

		private ScanPromptScreen(string label, string initial, Action<string> commit) {
			_label = label;
			_text.Append(initial ?? "");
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

		public override IEnumerable<ElementAction> GetActions() {
			yield return new ElementAction(ActionIds.Back, Loc.Msg("common.action.close"), _ => {
				Close();
				Tts.Speak(Loc.T("scanner.prompt.cancelled"), interrupt: true);
			});
		}

		private void Close() => ParentScreen?.RemoveChild(this);

		public override void OnPush() => _openFrame = Time.frameCount;

		// One line: the prompt's name and what has been typed. Typing is echoed by OnUpdate, so the
		// value is not a live part.
		public override void Build(GraphBuilder b) {
			b.AddItem(ControlId.Structural("scanner:prompt"), new NodeVtable {
				ControlType = ControlTypes.Text,
				Announcements = new[] {
					GraphNodes.LabelPart(() => _label),
					GraphNodes.ValuePart(() => _text.Length == 0 ? Loc.T("common.value.blank") : _text.ToString(), live: false),
				},
				ExcludeFromSearch = true,
				OnActivate = Commit,
				OnSecondary = DeleteLast,
				// Holding Backspace keeps deleting, and stops once the line is empty, so "blank" is
				// said once and not on every repeat.
				SecondaryRepeats = _text.Length > 0,
				OnDetails = () => { }, // Space types a space (it arrives as text); nothing to read
			});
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

		private void DeleteLast() {
			if (_text.Length == 0) {
				Tts.Speak(Loc.T("common.value.blank"), interrupt: true);
				return;
			}
			char removed = _text[_text.Length - 1];
			_text.Length--;
			Tts.Speak(Spoken(removed), interrupt: true);
		}

		private static string Spoken(char c) => c == ' ' ? Loc.T("scanner.prompt.space") : c.ToString();

		public override void OnUpdate() {
			string typed = TypedText.Take();
			// The key that opened the prompt may have typed something too: not part of the text.
			if (typed.Length == 0 || Time.frameCount == _openFrame) return;
			var kb = UnityEngine.InputSystem.Keyboard.current;
			// A chord types nothing. Ctrl and Alt together are AltGr, which does (Polish, German).
			if (kb != null && kb.ctrlKey.isPressed != kb.altKey.isPressed) return;
			foreach (char c in typed) {
				if (char.IsControl(c)) continue; // Enter and Backspace arrive as keys
				_text.Append(c);
				Tts.Speak(Spoken(c), interrupt: true);
			}
		}
	}
}
