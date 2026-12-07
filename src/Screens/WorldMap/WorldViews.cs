using System.Collections.Generic;
using ATSAccessibility.Map;
using Eremite.View.Popups;
using Eremite.WorldMap.UI;
using UnityEngine;

namespace ATSAccessibility.Screens.WorldMap {
	/// <summary>
	/// Where the world map's HUD views are. The game holds none of them in a field or a service:
	/// each is an object of the world scene's canvas that wires itself up. The scene has many
	/// copies of some classes (a currencies bar and a row of window buttons in the capital and in
	/// several popups), so a HUD view is one that sits on the map's own canvas, the one that holds
	/// the calendar, outside every popup.
	///
	/// Each is searched for once per world scene and the reference kept (only the reference: what
	/// is spoken is read from the view at the moment of speaking). A view the game destroys with
	/// its scene is looked for again.
	/// </summary>
	internal static class WorldViews {
		// How often a view that is not there is looked for. Finding scans the scene.
		private const float LocateEvery = 0.5f;

		private static WorldCalendarDisplay _calendar;
		private static float _nextCalendar;

		private static class One<T> where T : Component {
			public static T View;
			public static float NextLocate;
		}

		private static class Many<T> where T : Component {
			public static T[] Views;
			public static float NextLocate;
		}

		/// <summary>The calendar, of which the scene has one. Null off the world map.</summary>
		public static WorldCalendarDisplay Calendar {
			get {
				if (!HexMap.Loaded) return null;
				if (_calendar != null) return _calendar;
				if (Time.unscaledTime < _nextCalendar) return null;
				_nextCalendar = Time.unscaledTime + LocateEvery;
				_calendar = Object.FindObjectOfType<WorldCalendarDisplay>(true);
				return _calendar;
			}
		}

		private static class Anywhere<T> where T : Component {
			public static T View;
			public static float NextLocate;
		}

		/// <summary>The world scene's one object of this class, for a thing that is not on the
		/// HUD's canvas (the citadel on the map itself). Null off the world map.</summary>
		public static T InScene<T>() where T : Component {
			if (!HexMap.Loaded) return null;
			if (Anywhere<T>.View != null) return Anywhere<T>.View;
			if (Time.unscaledTime < Anywhere<T>.NextLocate) return null;
			Anywhere<T>.NextLocate = Time.unscaledTime + LocateEvery;
			Anywhere<T>.View = Object.FindObjectOfType<T>(true);
			return Anywhere<T>.View;
		}

		// The map's own canvas.
		private static Transform Root {
			get {
				var calendar = Calendar;
				return calendar != null ? calendar.transform.parent : null;
			}
		}

		/// <summary>The HUD's view of this class, shown or not. Null off the world map and while
		/// the HUD has none.</summary>
		public static T Get<T>() where T : Component {
			if (One<T>.View != null) return HexMap.Loaded ? One<T>.View : null;
			if (Time.unscaledTime < One<T>.NextLocate) return null;
			One<T>.NextLocate = Time.unscaledTime + LocateEvery;
			var all = Find<T>();
			One<T>.View = all.Length > 0 ? all[0] : null;
			return One<T>.View;
		}

		/// <summary>Every HUD view of this class, shown or not, in the HUD's order. Empty off the
		/// world map.</summary>
		public static T[] All<T>() where T : Component {
			var views = Many<T>.Views;
			if (views != null && views.Length > 0 && Alive(views)) return HexMap.Loaded ? views : System.Array.Empty<T>();
			if (Time.unscaledTime < Many<T>.NextLocate) return System.Array.Empty<T>();
			Many<T>.NextLocate = Time.unscaledTime + LocateEvery;
			Many<T>.Views = Find<T>();
			return Many<T>.Views;
		}

		private static T[] Find<T>() where T : Component {
			var root = Root;
			if (root == null) return System.Array.Empty<T>();
			var found = new List<T>();
			foreach (var view in root.GetComponentsInChildren<T>(true))
				if (!InPopup(view.transform, root)) found.Add(view);
			return found.ToArray();
		}

		private static bool InPopup(Transform at, Transform root) {
			for (var t = at; t != null && t != root; t = t.parent)
				if (t.GetComponent<Popup>() != null) return true;
			return false;
		}

		private static bool Alive<T>(T[] views) where T : Component {
			foreach (var view in views)
				if (view == null) return false;
			return true;
		}
	}
}
