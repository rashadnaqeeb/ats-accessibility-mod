using System;
using System.Collections.Generic;
using ATSAccessibility.UI.Graph;
using Eremite;
using Eremite.View;
using Eremite.View.Popups.Consumption;
using Eremite.View.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ATSAccessibility.UI.Controls {
	/// <summary>
	/// One line per control: <c>b.Button(popup.confirmButton)</c> adds the node for a live game
	/// control to the screen being built, with its identity taken from the control.
	///
	/// Every method skips a control that is null or that the game is not showing, so a screen lists
	/// all the controls its view has and each appears only while the game shows it. Each returns the
	/// node, so it can be adjusted in the same line:
	/// <c>b.Button(slot.button).WithValue(() => slot.price.text).WithDetails(Details.Of(slot.good))</c>.
	/// (For a skipped control the returned node is a detached one: adjusting it is harmless.)
	/// </summary>
	public static class GraphBuilderControls {
		/// <summary>Whether the game is showing this object now: it is active, and nothing above it
		/// hides it the other two ways the game uses, a fully transparent CanvasGroup (the tutorial
		/// hides HUD parts so) or a switched-off Canvas (the feedback form's notices).</summary>
		public static bool Shown(Component control) {
			if (control == null || !control.gameObject.activeInHierarchy) return false;
			for (Transform t = control.transform; t != null; t = t.parent)
				if (HiddenHere(t)) return false;
			return true;
		}

		/// <summary>Whether this one object hides itself and everything under it while active.</summary>
		public static bool HiddenHere(Transform t) {
			var group = t.GetComponent<CanvasGroup>();
			if (group != null && group.alpha <= 0.01f) return true;
			var canvas = t.GetComponent<Canvas>();
			return canvas != null && !canvas.enabled;
		}

		/// <summary>Add a node over a live control, under the control's own identity.</summary>
		public static NodeVtable Add(this GraphBuilder b, Component control, Func<NodeVtable> node) {
			if (!Shown(control)) return Detached();
			var made = node();
			b.AddItem(ControlNodes.Id(control), made);
			return made;
		}

		private static NodeVtable Detached() => new NodeVtable { Announcements = new List<NodeAnnouncement>() };

		/// <summary>See <see cref="ControlNodes.Button"/>.</summary>
		public static NodeVtable Button(this GraphBuilder b, Component button, Func<string> label = null)
			=> b.Add(button, () => ControlNodes.Button(button, label));

		/// <summary>See <see cref="ControlNodes.HoldButton"/>.</summary>
		public static NodeVtable HoldButton(this GraphBuilder b, ChargedButton button, Func<string> label = null)
			=> b.Add(button, () => ControlNodes.HoldButton(button, label));

		public static NodeVtable Toggle(this GraphBuilder b, Toggle toggle, Func<string> label = null)
			=> b.Add(toggle, () => ControlNodes.Toggle(toggle, label));

		public static NodeVtable Toggle(this GraphBuilder b, ToggleButton toggle, Func<string> label = null)
			=> b.Add(toggle, () => ControlNodes.Toggle(toggle, label));

		public static NodeVtable Toggle(this GraphBuilder b, ToggleMultiButton toggle, Func<string> label = null)
			=> b.Add(toggle, () => ControlNodes.Toggle(toggle, label));

		public static NodeVtable Toggle(this GraphBuilder b, MasterToggle toggle, Func<string> label = null)
			=> b.Add(toggle, () => ControlNodes.Toggle(toggle, label));

		/// <summary>A button the view treats as a switch; see <see cref="ControlNodes.Toggle(Component, Func{bool}, Func{string})"/>.</summary>
		public static NodeVtable Toggle(this GraphBuilder b, Component button, Func<bool> isOn, Func<string> label = null)
			=> b.Add(button, () => ControlNodes.Toggle(button, isOn, label));

		/// <summary>See <see cref="ControlNodes.Slider"/>.</summary>
		public static NodeVtable Slider(this GraphBuilder b, Slider slider, Func<string> label = null, Func<string> value = null)
			=> b.Add(slider, () => ControlNodes.Slider(slider, label, value));

		/// <summary>See <see cref="ControlNodes.Stepper"/>. The node's identity is the plus button's.</summary>
		public static NodeVtable Stepper(this GraphBuilder b, Func<string> label, Func<string> value, Component minus, Component plus)
			=> b.Add(plus, () => ControlNodes.Stepper(label, value, minus, plus));

		/// <summary>See <see cref="ControlNodes.Dropdown"/>.</summary>
		public static NodeVtable Dropdown(this GraphBuilder b, TMP_Dropdown dropdown, Func<string> label = null)
			=> b.Add(dropdown, () => ControlNodes.Dropdown(dropdown, label));

		/// <summary>See <see cref="ControlNodes.TextField"/>.</summary>
		public static NodeVtable TextField(this GraphBuilder b, TMP_InputField field, Func<string> label = null)
			=> b.Add(field, () => ControlNodes.TextField(field, label));

		public static NodeVtable Tab(this GraphBuilder b, TabsButton tab, Func<string> label = null)
			=> b.Add(tab, () => ControlNodes.Tab(tab, label));

		public static NodeVtable Tab(this GraphBuilder b, AnimatedTab tab, AnimatedTabsPanel panel, Func<string> label = null)
			=> b.Add(tab, () => ControlNodes.Tab(tab, panel, label));

		public static NodeVtable Tab(this GraphBuilder b, Component button, Func<bool> selected, Func<string> label = null)
			=> b.Add(button, () => ControlNodes.Tab(button, selected, label));

		/// <summary>See <see cref="ControlNodes.Choice"/>.</summary>
		public static NodeVtable Choice(this GraphBuilder b, Component button, Func<bool> selected, Func<string> label = null)
			=> b.Add(button, () => ControlNodes.Choice(button, selected, label));

		/// <summary>A line of the game's own text, read live. Skipped while hidden or empty.</summary>
		public static NodeVtable Text(this GraphBuilder b, TMP_Text text) {
			if (!Shown(text) || string.IsNullOrWhiteSpace(text.text)) return Detached();
			var node = ControlNodes.Text(text);
			b.AddItem(ControlId.Referenced(text, "text:" + text.GetInstanceID()), node);
			return node;
		}

		/// <summary>A line of text the screen composes itself (from the game's models or the mod's
		/// strings), read live. <paramref name="key"/> is its identity on this screen. Skipped while
		/// the text is empty.</summary>
		public static NodeVtable Line(this GraphBuilder b, string key, Func<string> text) {
			if (string.IsNullOrWhiteSpace(text())) return Detached();
			var node = GraphNodes.Text(text);
			b.AddItem(ControlId.Structural(key), node);
			return node;
		}
	}
}
