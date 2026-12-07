using System;
using System.Collections.Generic;
using ATSAccessibility.Map;
using ATSAccessibility.UI.Graph;
using UnityEngine;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// Where the settlement HUD's views are. The game keeps no list of them: each is a component
	/// somewhere on the HUD canvas that looks after itself. So a view is searched for once per
	/// settlement and the object is kept; a kept object that the game has destroyed (a new
	/// settlement) is searched for again. While a view is missing the search is repeated at most
	/// twice a second. Only the reference is kept, never anything read from it.
	/// </summary>
	internal static class HudViews {
		private const float RetryAfter = 0.5f;
		// A class this settlement has no view of at all is looked for less and less often.
		private const float LongestRetry = 16f;

		private static readonly Dictionary<Type, Component> _one = new Dictionary<Type, Component>();
		private static readonly Dictionary<Type, Component[]> _all = new Dictionary<Type, Component[]>();
		private static readonly Dictionary<Type, Component> _control = new Dictionary<Type, Component>();
		private static readonly Dictionary<Type, float> _retryAt = new Dictionary<Type, float>();
		private static readonly Dictionary<Type, float> _retryEvery = new Dictionary<Type, float>();

		/// <summary>The settlement HUD's only view of this class, shown or not, or null.</summary>
		public static T Get<T>() where T : Component {
			if (_one.TryGetValue(typeof(T), out Component kept) && kept != null) return (T)kept;
			if (!MaySearch(typeof(T))) return null;
			var found = UnityEngine.Object.FindObjectOfType<T>(true);
			_one[typeof(T)] = found;
			return found;
		}

		/// <summary>Every view of this class the HUD has, shown or not, in the order of the game's
		/// hierarchy. For classes the HUD holds several of with nothing listing them (the speed
		/// buttons, the two halves of the reputation bar).</summary>
		public static IReadOnlyList<T> All<T>() where T : Component {
			if (_all.TryGetValue(typeof(T), out Component[] kept) && kept.Length > 0 && kept[0] != null) return (T[])kept;
			if (!MaySearch(typeof(T))) return Array.Empty<T>();
			T[] found = UnityEngine.Object.FindObjectsOfType<T>(true);
			Array.Sort(found, (a, b) => string.CompareOrdinal(HierarchyOrder(a.transform), HierarchyOrder(b.transform)));
			_all[typeof(T)] = found;
			return found;
		}

		/// <summary>The view of this class in the HUD's row of buttons (ControlHUD). The game puts the
		/// same button classes in the top menu of every window as well, so these are looked for
		/// under the row and nowhere else.</summary>
		public static T Control<T>() where T : Component {
			if (_control.TryGetValue(typeof(T), out Component kept) && kept != null) return (T)kept;
			var row = Get<Eremite.View.HUD.ControlHUD>();
			if (row == null || !MaySearch(typeof(T))) return null;
			var found = row.GetComponentInChildren<T>(true);
			_control[typeof(T)] = found;
			return found;
		}

		private static bool MaySearch(Type type) {
			if (!SettlementMap.Loaded) return false;
			float now = Time.unscaledTime;
			if (_retryAt.TryGetValue(type, out float at) && now < at) return false;
			// A view that was found and is gone means a new settlement: start again quickly.
			bool lost = _one.TryGetValue(type, out Component one) && !ReferenceEquals(one, null)
				|| _control.TryGetValue(type, out Component control) && !ReferenceEquals(control, null);
			float every = !lost && _retryEvery.TryGetValue(type, out float last) ? Mathf.Min(last * 2f, LongestRetry) : RetryAfter;
			_retryEvery[type] = every;
			_retryAt[type] = now + every;
			return true;
		}

		/// <summary>The focus identity of a line that shows a thing through one of the HUD's pooled
		/// slots. The game refills such slots in order, so the slot object says nothing about what
		/// is in it: the line is known by the thing (the alert, the order, the effect), and when the
		/// thing goes the focus lands on a neighbour and says so.</summary>
		public static ControlId Shown(string kind, object thing) => ControlId.Referenced(thing, (kind, thing));

		// A sort key that puts objects in the order the hierarchy draws them: each ancestor's place
		// among its siblings, from the root down.
		private static string HierarchyOrder(Transform t) {
			var parts = new List<string>();
			for (; t != null; t = t.parent) parts.Add(t.GetSiblingIndex().ToString("D4"));
			parts.Reverse();
			return string.Join("/", parts);
		}
	}
}
