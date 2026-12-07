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
	/// Declares what one game view shows, in the order the view holds it: each shown text as a
	/// line, each shown control as its node. It is what a screen uses for a view that is only texts
	/// and plain controls (a message with buttons, a page of settings), so such a screen needs no
	/// line per control. It reads only the view the screen hands it; nothing here goes looking for
	/// interface the screen did not name.
	///
	/// What it does with what it meets, top to bottom:
	/// - a control of a kind <see cref="ControlNodes"/> knows becomes that node;
	/// - a text that is the name of a control (inside or beside it) is spoken with the control and
	///   not again as a line;
	/// - any other shown, non-empty text becomes a line;
	/// - a button with no name at all (no text, no tooltip) is left out, as are progress bars,
	///   scrollbars and anything hidden, fully transparent or on a switched-off canvas.
	///
	/// A screen steers it before <see cref="Read"/>:
	/// - <see cref="Skip"/>: leave an object and everything under it out (the screen declares it
	///   itself, elsewhere or differently);
	/// - <see cref="On{T}"/>: when an object carries the game component T (a slot class, a row
	///   class), call the screen instead and do not read inside it;
	/// - <see cref="Use"/>: use the screen's own node for one control.
	/// </summary>
	public sealed class ViewReader {
		private readonly GraphBuilder _b;
		private readonly HashSet<Transform> _skip = new HashSet<Transform>();
		private readonly HashSet<TMP_Text> _names = new HashSet<TMP_Text>();
		private readonly Dictionary<Component, NodeVtable> _own = new Dictionary<Component, NodeVtable>();
		private readonly List<KeyValuePair<Type, Action<Component>>> _handlers = new List<KeyValuePair<Type, Action<Component>>>();

		public ViewReader(GraphBuilder b) {
			_b = b;
		}

		/// <summary>Leave these objects, and everything under them, out. Nulls are ignored.</summary>
		public ViewReader Skip(params Component[] objects) {
			if (objects != null)
				foreach (var o in objects)
					if (o != null) _skip.Add(o.transform);
			return this;
		}

		/// <summary>The same for plain GameObjects.</summary>
		public ViewReader Skip(params GameObject[] objects) {
			if (objects != null)
				foreach (var o in objects)
					if (o != null) _skip.Add(o.transform);
			return this;
		}

		/// <summary>When the reader meets an object with component <typeparamref name="T"/>, it
		/// calls <paramref name="declare"/> (which adds whatever nodes it wants) and does not read
		/// inside that object. Handlers are tried in the order they were added, before the
		/// reader's own.</summary>
		public ViewReader On<T>(Action<T> declare) where T : Component {
			_handlers.Add(new KeyValuePair<Type, Action<Component>>(typeof(T), c => declare((T)c)));
			return this;
		}

		/// <summary>Use this node for this control instead of the reader's own.</summary>
		public ViewReader Use(Component control, NodeVtable node) {
			if (control != null && node != null) _own[control] = node;
			return this;
		}

		/// <summary>Declare everything shown under <paramref name="root"/>.</summary>
		public void Read(Transform root) {
			if (root == null || !root.gameObject.activeInHierarchy) return;
			CollectNames(root);
			Walk(root);
		}

		// The texts that name a control: spoken with it, so not also as lines.
		private void CollectNames(Transform root) {
			foreach (var selectable in root.GetComponentsInChildren<Selectable>(false)) Name(selectable);
			foreach (var toggle in root.GetComponentsInChildren<ToggleButton>(false)) Name(toggle);
			foreach (var toggle in root.GetComponentsInChildren<ToggleMultiButton>(false)) Name(toggle);
			foreach (var toggle in root.GetComponentsInChildren<MasterToggle>(false)) Name(toggle);
			foreach (var tab in root.GetComponentsInChildren<TabsButton>(false)) Name(tab);
		}

		private void Name(Component control) {
			var text = ControlLabels.TextOf(control);
			if (text != null) _names.Add(text);
		}

		private void Walk(Transform t) {
			if (!t.gameObject.activeSelf || _skip.Contains(t)) return;
			var group = t.GetComponent<CanvasGroup>();
			if (group != null && group.alpha <= 0.01f) return;
			var canvas = t.GetComponent<Canvas>();
			if (canvas != null && !canvas.enabled) return; // a panel the game hides by switching its canvas off
			if (Declare(t)) return;
			for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i));
		}

		// True when the object was handled as a whole and its children are not to be read.
		private bool Declare(Transform t) {
			foreach (var handler in _handlers) {
				var component = t.GetComponent(handler.Key);
				if (component == null) continue;
				handler.Value(component);
				return true;
			}

			// The game's wrappers first: each owns a plain Button that must not be read again.
			var tab = t.GetComponent<TabsButton>();
			if (tab != null) return Add(tab, () => ControlNodes.Tab(tab));
			var toggleButton = t.GetComponent<ToggleButton>();
			if (toggleButton != null) return Add(toggleButton, () => ControlNodes.Toggle(toggleButton));
			var toggleMulti = t.GetComponent<ToggleMultiButton>();
			if (toggleMulti != null) return Add(toggleMulti, () => ControlNodes.Toggle(toggleMulti));
			var master = t.GetComponent<MasterToggle>();
			if (master != null) return Add(master, () => ControlNodes.Toggle(master));

			var selectable = t.GetComponent<Selectable>();
			if (selectable != null) {
				switch (selectable) {
					case ChargedButton charged: return Add(charged, () => ControlNodes.HoldButton(charged));
					case TMP_InputField field: return Add(field, () => ControlNodes.TextField(field));
					case TMP_Dropdown dropdown: return Add(dropdown, () => ControlNodes.Dropdown(dropdown));
					case Toggle toggle: return Add(toggle, () => ControlNodes.Toggle(toggle));
					case Slider slider:
						// A slider the player cannot move is a progress bar: a dedicated line's job.
						if (slider.interactable && slider.handleRect != null) Add(slider, () => ControlNodes.Slider(slider));
						return true;
					case Scrollbar _: return true;
					case Button _:
					case MultiButton _:
						// A button nothing names is decoration (a click catcher, an icon with no tooltip).
						if (_own.ContainsKey(selectable) || !string.IsNullOrWhiteSpace(ControlLabels.Of(selectable)))
							Add(selectable, () => ControlNodes.Button(selectable));
						return true;
					default: return true;
				}
			}

			var text = t.GetComponent<TMP_Text>();
			if (text != null && !_names.Contains(text)) _b.Text(text);
			return false;
		}

		private bool Add(Component control, Func<NodeVtable> node) {
			_b.Add(control, () => _own.TryGetValue(control, out var own) ? own : node());
			return true;
		}
	}
}
