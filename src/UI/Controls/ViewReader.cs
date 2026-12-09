using System;
using System.Collections.Generic;
using ATSAccessibility.UI.Graph;
using Eremite;
using Eremite.View;
using Eremite.View.HUD;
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
	/// - a good slot or an effect slot (the game's GoodSlot, EffectSlot) becomes one line, "10
	///   Planks" or the effect's name and amount, with the thing's details on Space;
	/// - a text that is the name of a control (inside or beside it) is spoken with the control and
	///   not again as a line;
	/// - any other shown, non-empty text becomes a line;
	/// - a button with no name at all (no text, no tooltip) is left out, as are scrollbars and
	///   anything hidden, fully transparent or on a switched-off canvas;
	/// - a progress bar (a slider the player cannot move) is not a control: only the text it
	///   carries is read, as a line.
	///
	/// A screen steers it before <see cref="Read"/>:
	/// - <see cref="Skip"/>: leave an object and everything under it out (the screen declares it
	///   itself, elsewhere or differently);
	/// - <see cref="On{T}"/>: when an object carries the game component T (a slot class, a row
	///   class), call the screen instead and do not read inside it;
	/// - <see cref="At"/>: the same for one particular object;
	/// - <see cref="Use"/>: use the screen's own node for one control;
	/// - <see cref="Headings"/>: the view is made of sections with a heading each.
	/// </summary>
	public sealed class ViewReader {
		private readonly GraphBuilder _b;
		private readonly HashSet<Transform> _skip = new HashSet<Transform>();
		private readonly HashSet<TMP_Text> _names = new HashSet<TMP_Text>();
		private readonly Dictionary<Component, NodeVtable> _own = new Dictionary<Component, NodeVtable>();
		private readonly Dictionary<Transform, Action> _at = new Dictionary<Transform, Action>();
		private readonly List<KeyValuePair<Type, Action<Component>>> _handlers = new List<KeyValuePair<Type, Action<Component>>>();

		private string _headings; // how the names of heading texts start, or null
		private bool _groups;     // sections are groups that open and close, not headings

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

		/// <summary>When the reader reaches this one object, call <paramref name="declare"/> and do
		/// not read inside it (a row the screen wants as one line, say a label and its value).</summary>
		public ViewReader At(Component place, Action declare) {
			if (place != null && declare != null) _at[place.transform] = declare;
			return this;
		}

		/// <summary>Use this node for this control instead of the reader's own.</summary>
		public ViewReader Use(Component control, NodeVtable node) {
			if (control != null && node != null) _own[control] = node;
			return this;
		}

		/// <summary>An object with a shown child text the game named "Header", or
		/// <paramref name="name"/>, is a section: the text is spoken on entering the section and is no line of its own, and Ctrl+Up and
		/// Ctrl+Down jump between sections. With <paramref name="groups"/> each section is instead a
		/// group, closed until Right opens it; typing still finds what is inside a closed one.</summary>
		public ViewReader Headings(string name = "Header", bool groups = false) {
			_headings = name;
			_groups = groups;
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
			// Only controls the reader declares take a name: a progress bar or a scrollbar must not
			// swallow the heading beside it.
			foreach (var selectable in root.GetComponentsInChildren<Selectable>(false))
				if (!(selectable is Scrollbar) && !(selectable is Slider slider && !Movable(slider))) Name(selectable);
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
			if (!t.gameObject.activeSelf || _skip.Contains(t) || GraphBuilderControls.HiddenHere(t)) return;
			if (Declare(t)) return;
			var heading = _headings != null ? HeadingOf(t) : null;
			if (heading != null && _groups) {
				var id = ControlId.Referenced(t, "view:section:" + t.GetInstanceID());
				_b.BeginGroup(id, GraphNodes.Group(() => heading.text, searchInside: true));
				// A closed section is not walked: the walk runs several times a second.
				if (_b.IsExpanded(id))
					for (int i = 0; i < t.childCount; i++)
						if (t.GetChild(i) != heading.transform) Walk(t.GetChild(i));
				_b.EndGroup();
				return;
			}
			if (heading != null) _b.PushContext(heading.text);
			for (int i = 0; i < t.childCount; i++)
				if (heading == null || t.GetChild(i) != heading.transform) Walk(t.GetChild(i));
			if (heading != null) _b.PopContext();
		}

		private TMP_Text HeadingOf(Transform section) {
			for (int i = 0; i < section.childCount; i++) {
				var child = section.GetChild(i);
				if (!child.gameObject.activeSelf || _skip.Contains(child) || !child.name.StartsWith(_headings, StringComparison.Ordinal)) continue;
				var text = child.GetComponent<TMP_Text>();
				if (text != null && !_names.Contains(text) && !string.IsNullOrWhiteSpace(text.text)) return text;
			}
			return null;
		}

		// One list for every object's components: the walk runs several times a second.
		private readonly List<Component> _components = new List<Component>();

		private T Find<T>() where T : class {
			foreach (var component in _components)
				if (component is T found) return found;
			return null;
		}

		// True when the object was handled as a whole and its children are not to be read.
		private bool Declare(Transform t) {
			if (_at.TryGetValue(t, out var declare)) {
				declare();
				return true;
			}
			t.GetComponents(_components);
			foreach (var handler in _handlers)
				foreach (var component in _components)
					if (handler.Key.IsInstanceOfType(component)) {
						handler.Value(component);
						return true;
					}

			// The two slots nearly every view shows: a good with its amount, an effect. Each is one
			// line with the thing's details on Space.
			var good = Find<GoodSlot>();
			if (good != null) { _b.Good(good); return true; }
			var effect = Find<EffectSlot>();
			if (effect != null) { _b.Effect(effect); return true; }

			// The game's wrappers first: each owns a plain Button that must not be read again.
			var tab = Find<TabsButton>();
			if (tab != null) return Add(tab, () => ControlNodes.Tab(tab));
			var toggleButton = Find<ToggleButton>();
			if (toggleButton != null) return Add(toggleButton, () => ControlNodes.Toggle(toggleButton));
			var toggleMulti = Find<ToggleMultiButton>();
			if (toggleMulti != null) return Add(toggleMulti, () => ControlNodes.Toggle(toggleMulti));
			var master = Find<MasterToggle>();
			if (master != null) return Add(master, () => ControlNodes.Toggle(master));

			var selectable = Find<Selectable>();
			if (selectable != null) {
				switch (selectable) {
					case ChargedButton charged: return Add(charged, () => ControlNodes.HoldButton(charged));
					case TMP_InputField field: return Add(field, () => ControlNodes.TextField(field));
					case TMP_Dropdown dropdown: return Add(dropdown, () => ControlNodes.Dropdown(dropdown));
					case Toggle toggle: return Add(toggle, () => ControlNodes.Toggle(toggle));
					case Slider slider:
						// A slider the player cannot move is a progress bar: not a control, but any
						// text it carries ("0/10000") is read as a line like any other.
						if (!Movable(slider)) return false;
						return Add(slider, () => ControlNodes.Slider(slider));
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

			var text = Find<TMP_Text>();
			if (text != null && !_names.Contains(text)) _b.Text(text);
			return false;
		}

		private static bool Movable(Slider slider) => slider.interactable && slider.handleRect != null;

		private bool Add(Component control, Func<NodeVtable> node) {
			_b.Add(control, () => _own.TryGetValue(control, out var own) ? own : node());
			return true;
		}
	}
}
