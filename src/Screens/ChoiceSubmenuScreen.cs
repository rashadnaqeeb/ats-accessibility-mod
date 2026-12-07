using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Screens {
	/// <summary>
	/// A list of options to pick from (a dropdown's values, a "choose one" menu), pushed as a CHILD
	/// SCREEN of whatever screen opened it (<see cref="Screen.PushChild"/>). As a child it is the
	/// focused screen while open and owns the keyboard; selecting an option or pressing Escape removes
	/// it, and ScreenManager re-focuses the parent on its remembered control (the dropdown).
	///
	/// The option list is fixed per instance, and focus starts on the CURRENT option, so opening reads
	/// the selected value first. Option labels come from the caller, usually the game's own text.
	/// </summary>
	public sealed class ChoiceSubmenuScreen: Screen {
		private readonly string _title;
		private readonly List<string> _options;
		private readonly int _current;
		private readonly Action<int> _onSelect;
		private readonly Action<int> _details; // optional: Space/F1 on option i (owns the whole behavior)

		public ChoiceSubmenuScreen(string title, List<string> options, int current, Action<int> onSelect,
			Action<int> details = null) {
			_title = title;
			_options = options ?? new List<string>();
			_current = current;
			_onSelect = onSelect;
			_details = details;
			Wrap = true;
		}

		/// <summary>Open the list as a child of the focused screen. <paramref name="current"/> is the
		/// index focus starts on (-1 for none); <paramref name="onSelect"/> gets the picked index (the
		/// caller sets the live control); <paramref name="details"/>, when given, is an option's
		/// Space/F1.</summary>
		public static void Open(string title, List<string> options, int current, Action<int> onSelect,
			Action<int> details = null) {
			ScreenManager.Current?.PushChild(new ChoiceSubmenuScreen(title, options, current, onSelect, details));
		}

		public override string Key => "overlay.choicesubmenu";
		public override string ScreenName => _title;
		public override bool IsActive() => false; // never polled: only ever a child screen

		public override IEnumerable<ElementAction> GetActions() {
			// Back closes the list without changing the value.
			yield return new ElementAction(ActionIds.Back, Loc.Msg("common.action.close"), _ => Close());
		}

		private void Close() => ParentScreen?.RemoveChild(this);

		public override void Build(GraphBuilder b) {
			for (int i = 0; i < _options.Count; i++) {
				int idx = i;
				string label = _options[i];
				// The list is ephemeral (a fresh instance per open, closed by the selection itself), so
				// the selected state cannot change while it lives.
				var vt = GraphNodes.ChoiceOption(
					() => label, () => idx == _current,
					() => { _onSelect?.Invoke(idx); Close(); });
				if (_details != null) vt.OnDetails = () => _details(idx);
				b.AddItem(ControlId.Structural("choice:" + i), vt);
			}
			if (_current >= 0 && _current < _options.Count)
				b.SetStart(ControlId.Structural("choice:" + _current)); // land on the current option
		}
	}
}
