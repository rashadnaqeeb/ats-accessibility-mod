using System;
using System.Collections.Generic;
using ATSAccessibility.Map;
using ATSAccessibility.UI.Graph;
using Eremite;
using Eremite.Buildings.UI;
using Eremite.Controller;
using Eremite.View.HUD;
using Eremite.View.Popups;
using UnityEngine;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// Where the settlement HUD's views are. The game keeps no list of them: each is a component
	/// somewhere on the HUD canvas that looks after itself.
	///
	/// They are found in one walk over the game's two interface canvases (the HUD and the markers
	/// over the map), which the game's blackboard holds. The walk leaves out the windows, the
	/// building panels and the tooltips, which hang on the same canvas and are most of it, and
	/// notes every view component it passes by class. It is done once per settlement, the first
	/// time a view is asked for, and again when the canvas is a new one. (Asking Unity for each
	/// class in turn searched the whole scene every time: twenty such searches froze the first Tab
	/// into the HUD for most of a second.)
	///
	/// Only references to the views are kept, never anything read from them.
	/// </summary>
	internal static class HudViews {
		// A class the walk did not find is not looked for again at once: every HUD view is in the
		// scene from the start, so a miss is nearly always a view this game does not have.
		private const float WalkAgainAfter = 30f;

		private static readonly Dictionary<Type, List<Component>> _views = new Dictionary<Type, List<Component>>();
		private static readonly List<MonoBehaviour> _found = new List<MonoBehaviour>();
		private static Canvas _hud;     // the canvas the walk was made over
		private static Canvas _markers;
		private static float _walkAgainAt;

		/// <summary>The settlement HUD's only view of this class, shown or not, or null.</summary>
		public static T Get<T>() where T : Component {
			List<Component> views = Of(typeof(T));
			return views != null && views.Count > 0 ? (T)views[0] : null;
		}

		/// <summary>Every view of this class the HUD has, shown or not, in the order of the game's
		/// hierarchy. For classes the HUD holds several of with nothing listing them (the two halves
		/// of the reputation bar).</summary>
		public static IReadOnlyList<Component> All<T>() where T : Component
			=> (IReadOnlyList<Component>)Of(typeof(T)) ?? Array.Empty<Component>();

		/// <summary>The view of this class in the HUD's row of buttons (ControlHUD). The game puts the
		/// same button classes in the top menu of every window as well; those are not the HUD's.</summary>
		public static T Control<T>() where T : Component {
			var row = Get<ControlHUD>();
			List<Component> views = row != null ? Of(typeof(T)) : null;
			if (views == null) return null;
			foreach (Component view in views)
				if (view != null && view.transform.IsChildOf(row.transform)) return (T)view;
			return null;
		}

		/// <summary>The focus identity of a line that shows a thing through one of the HUD's pooled
		/// slots. The game refills such slots in order, so the slot object says nothing about what
		/// is in it: the line is known by the thing (the alert, the order, the effect), and when the
		/// thing goes the focus lands on a neighbour and says so.</summary>
		public static ControlId Shown(string kind, object thing) => ControlId.Referenced(thing, (kind, thing));

		private static List<Component> Of(Type type) {
			if (!SettlementMap.Loaded) return null;
			Canvas hud = MB.BlackboardService.MainCanvas.Value;
			if (hud == null) return null;
			bool current = ReferenceEquals(hud, _hud) && ReferenceEquals(MB.BlackboardService.WorldCanvas.Value, _markers);
			if (!current) Walk(hud);
			if (_views.TryGetValue(type, out List<Component> views) && views.Count > 0 && views[0] != null) return views;
			// Not there. Walk once more after a while, in case the game made the view late.
			if (current && Time.unscaledTime >= _walkAgainAt) {
				Walk(hud);
				if (_views.TryGetValue(type, out views) && views.Count > 0) return views;
			}
			return null;
		}

		private static void Walk(Canvas hud) {
			_views.Clear();
			_hud = hud;
			_markers = MB.BlackboardService.WorldCanvas.Value;
			_walkAgainAt = Time.unscaledTime + WalkAgainAfter;
			// From the top canvas, should the blackboard ever hold one nested in it.
			Note(hud.rootCanvas.transform);
			if (_markers != null) Note(_markers.rootCanvas.transform);
		}

		// Note the view components on this object and under it, in hierarchy order. A window, a
		// building panel or the tooltips' holder is left out with everything in it.
		private static void Note(Transform at) {
			at.GetComponents(_found);
			foreach (MonoBehaviour view in _found)
				if (view is Popup || view is PreviewPanel || view is TooltipsRegister) return;
			foreach (MonoBehaviour view in _found) {
				// The game's own view classes only (they all derive from its MB), not Unity's images
				// and layouts. A script the game no longer has is null here.
				if (!(view is MB)) continue;
				Type type = view.GetType();
				if (!_views.TryGetValue(type, out List<Component> views)) _views.Add(type, views = new List<Component>());
				views.Add(view);
			}
			// _found is reused by the calls below: nothing reads it after this point.
			for (int i = 0; i < at.childCount; i++) Note(at.GetChild(i));
		}
	}
}
