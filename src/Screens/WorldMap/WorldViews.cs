using ATSAccessibility.Map;
using UnityEngine;

namespace ATSAccessibility.Screens.WorldMap {
	/// <summary>
	/// Where the world map's HUD views are. The game holds none of them in a field or a service:
	/// each is an object of the world scene that wires itself up. So each is searched for once per
	/// world scene and the reference kept (only the reference: what is spoken is read from the view
	/// at the moment of speaking). A view the game destroys with its scene is looked for again.
	/// </summary>
	internal static class WorldViews {
		// How often a view that is not there is looked for. Finding scans the scene.
		private const float LocateEvery = 0.5f;

		private static class One<T> where T : Component {
			public static T View;
			public static float NextLocate;
		}

		private static class Many<T> where T : Component {
			public static T[] Views;
			public static float NextLocate;
		}

		/// <summary>The scene's one view of this class, shown or not. Null off the world map and
		/// while the scene has none.</summary>
		public static T Get<T>() where T : Component {
			if (!HexMap.Loaded) return null;
			if (One<T>.View != null) return One<T>.View;
			if (Time.unscaledTime < One<T>.NextLocate) return null;
			One<T>.NextLocate = Time.unscaledTime + LocateEvery;
			One<T>.View = Object.FindObjectOfType<T>(true);
			return One<T>.View;
		}

		/// <summary>Every view of this class in the scene, shown or not, for a class the scene has
		/// several of (a button that sits on the HUD and again in the capital). Empty off the world
		/// map. The callers ask each one whether it is shown.</summary>
		public static T[] All<T>() where T : Component {
			if (!HexMap.Loaded) return System.Array.Empty<T>();
			var views = Many<T>.Views;
			if (views != null && views.Length > 0 && Alive(views)) return views;
			if (Time.unscaledTime < Many<T>.NextLocate) return System.Array.Empty<T>();
			Many<T>.NextLocate = Time.unscaledTime + LocateEvery;
			Many<T>.Views = Object.FindObjectsOfType<T>(true);
			return Many<T>.Views;
		}

		private static bool Alive<T>(T[] views) where T : Component {
			foreach (var view in views)
				if (view == null) return false;
			return true;
		}
	}
}
