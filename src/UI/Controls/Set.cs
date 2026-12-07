using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ATSAccessibility.UI.Controls {
	/// <summary>
	/// Sets the game's live value controls through the Unity control itself, so the game's own
	/// listeners fire exactly as they do for the mouse. A screen never writes the preference or
	/// calls the service behind the control. Each method answers false when the control could not
	/// be used, so the caller can speak the refusal.
	/// </summary>
	public static class Set {
		/// <summary>Flip a Unity Toggle by clicking it (the click also plays the toggle's sound).</summary>
		public static bool Flip(Toggle toggle) => Press.Left(toggle);

		/// <summary>Put a Unity Toggle in a given state; clicks it only when it differs.</summary>
		public static bool Toggle(Toggle toggle, bool on) {
			if (!Press.CanPress(toggle)) return false;
			return toggle.isOn == on || Press.Left(toggle);
		}

		/// <summary>Set a slider's value, clamped to its range. The slider notifies its listeners.</summary>
		public static bool Slider(Slider slider, float value) {
			if (!Press.CanPress(slider)) return false;
			slider.value = Mathf.Clamp(value, slider.minValue, slider.maxValue);
			return true;
		}

		/// <summary>Move a slider one step. A whole-number slider steps by 1, or by a tenth of its
		/// range for a large step; any other slider by a hundredth of its range, or a tenth.</summary>
		public static bool SliderStep(Slider slider, int sign, bool large) {
			if (!Press.CanPress(slider)) return false;
			float range = slider.maxValue - slider.minValue;
			float step;
			if (slider.wholeNumbers) step = large ? Mathf.Max(1f, Mathf.Round(range / 10f)) : 1f;
			else step = large ? range / 10f : range / 100f;
			return Slider(slider, slider.value + sign * step);
		}

		/// <summary>Pick a dropdown option by index. The dropdown notifies its listeners; some of the
		/// game's listeners refuse the pick and put the old value back, which the live value shows.</summary>
		public static bool Dropdown(TMP_Dropdown dropdown, int index) {
			if (!Press.CanPress(dropdown)) return false;
			if (index < 0 || index >= dropdown.options.Count) return false;
			dropdown.value = index;
			return true;
		}

		/// <summary>Write a text field's text. The field notifies its value listeners; with
		/// <paramref name="commit"/> it also notifies its end-of-edit listeners, which is what the
		/// game's search boxes and name fields act on. For typing by the player use
		/// <see cref="TextEntry"/> instead.</summary>
		public static bool Text(TMP_InputField field, string text, bool commit = true) {
			if (!Press.CanPress(field)) return false;
			field.text = text ?? "";
			if (commit) field.onEndEdit.Invoke(field.text);
			return true;
		}
	}
}
