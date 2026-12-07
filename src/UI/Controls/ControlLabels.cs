using ATSAccessibility.UI.Tooltips;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ATSAccessibility.UI.Controls {
	/// <summary>
	/// Finds the text a sighted player reads as a control's name. The game keeps no reference from
	/// a control to its label: a button's label is a text inside it, a toggle's, slider's or
	/// dropdown's label is a text beside it in the same row, and an icon button is named only by
	/// its tooltip. All of it is read live from the shown texts and returned raw (the speech layer
	/// cleans rich text).
	///
	/// A screen that knows better passes its own label to the node factory instead.
	/// </summary>
	public static class ControlLabels {
		// How far up from a control its row can be: control, its wrapper, the row.
		private const int RowDepth = 3;

		/// <summary>The control's name: the text inside it (for a control that carries its own),
		/// else the text beside it in its row, else a text field's placeholder, else its tooltip's
		/// name. Null when it has none.</summary>
		public static string Of(Component control) {
			var text = TextOf(control);
			if (text != null) return text.text;
			// A text field with nothing beside it is named by its placeholder, as on screen.
			if (control is TMP_InputField field && field.placeholder is TMP_Text placeholder
				&& !string.IsNullOrWhiteSpace(placeholder.text)) return placeholder.text;
			return TooltipName(control);
		}

		/// <summary>The text object that names the control: inside it, else beside it. Null when
		/// only a tooltip names it. A reader that lists a view's texts uses this to leave out the
		/// ones that are already spoken as a control's name.</summary>
		public static TMP_Text TextOf(Component control) {
			if (control == null) return null;
			if (IsButton(control)) return Inside(control); // a button is never named by a text beside it
			return (HasOwnText(control) ? Inside(control) : null) ?? Beside(control);
		}

		/// <summary>The first shown, non-empty text inside the control.</summary>
		public static TMP_Text Inside(Component control) {
			if (control == null) return null;
			foreach (var text in control.GetComponentsInChildren<TMP_Text>(false))
				if (Shown(text)) return text;
			return null;
		}

		/// <summary>The first shown, non-empty text beside the control: in its parent, or up to
		/// <see cref="RowDepth"/> levels up as long as that level holds no other control (a level
		/// with several controls is a list of rows, not a row).</summary>
		public static TMP_Text Beside(Component control) {
			if (control == null) return null;
			Transform inner = control.transform;
			for (int depth = 0; depth < RowDepth && inner.parent != null; depth++) {
				Transform row = inner.parent;
				foreach (var other in row.GetComponentsInChildren<Selectable>(false))
					if (!other.transform.IsChildOf(control.transform)) return null;
				foreach (var text in row.GetComponentsInChildren<TMP_Text>(false))
					if (!text.transform.IsChildOf(control.transform) && Shown(text)) return text;
				inner = row;
			}
			return null;
		}

		/// <summary>The label of a row that holds several controls: the first shown text directly
		/// under the control's parent row that is not part of any control. For a screen to name
		/// each control of such a row itself (<see cref="Beside"/> gives up on a row of several).</summary>
		public static string RowLabel(Component control) {
			if (control == null || control.transform.parent == null) return null;
			Transform row = control.transform.parent;
			foreach (var text in row.GetComponentsInChildren<TMP_Text>(false))
				if (Shown(text) && text.GetComponentInParent<Selectable>() == null) return text.text;
			return null;
		}

		/// <summary>The name the control's tooltip gives it (or the name of the thing its slot
		/// holds), read at rest without showing the tooltip. Null when it has none.</summary>
		public static string TooltipName(Component control) {
			if (control == null) return null;
			string name = Details.NameOfControl(control);
			return string.IsNullOrWhiteSpace(name) ? null : name;
		}

		// A dropdown's inner text is its current option and a text field's is what was typed: neither
		// is a name. A slider has no text of its own.
		private static bool HasOwnText(Component control)
			=> !(control is TMP_Dropdown) && !(control is TMP_InputField) && !(control is Slider);

		// A lone picture button would otherwise take the nearest heading as its name.
		private static bool IsButton(Component control) => control is Button || control is Eremite.MultiButton;

		// Shown and readable: a text faded out to nothing (a note a button flashes when used) is not a name.
		private static bool Shown(TMP_Text text)
			=> text != null && text.enabled && text.alpha > 0.01f && !string.IsNullOrWhiteSpace(text.text);
	}
}
