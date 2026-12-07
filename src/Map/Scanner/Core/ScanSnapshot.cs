using System;
using System.Collections.Generic;
using ATSAccessibility.UI;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>One thing in a snapshot: the entry, and where it was when the snapshot was built.</summary>
	public sealed class SnapInstance {
		public ScanEntry Entry;
		/// <summary>Copied from the entry, so the navigator can find the same thing again after a rebuild.</summary>
		public string Key;
		public ScanPos Position;
		/// <summary>Distance from the snapshot's origin when it was built.</summary>
		public int Distance;
	}

	/// <summary>Things with one name.</summary>
	public sealed class SnapItem {
		/// <summary>The name they were grouped under.</summary>
		public string Name;
		public List<SnapInstance> Instances = new List<SnapInstance>();
		/// <summary>In a search snapshot, how well the name matched (lower is better).</summary>
		public int Tier;
	}

	public sealed class SnapSubcategory {
		public string Key;
		public ScanLabel Label;
		public List<SnapItem> Items = new List<SnapItem>();
		internal Dictionary<string, SnapItem> ItemsById = new Dictionary<string, SnapItem>();
	}

	public sealed class SnapCategory {
		public string Key;
		public ScanLabel Label;
		public bool Resort;
		public bool AutoMove;
		/// <summary>"All" first, then the named subcategories.</summary>
		public List<SnapSubcategory> Subcategories = new List<SnapSubcategory>();
		internal Dictionary<string, SnapSubcategory> SubsByKey;
		internal List<CustomMatcher> Matchers;
	}

	internal sealed class CustomMatcher {
		public SnapSubcategory Sub;
		/// <summary>Entry, its lowercased name, its lowercased instance name (or null).</summary>
		public Func<ScanEntry, string, string, bool> Matches;
	}

	/// <summary>
	/// Everything the backends found at one moment, sorted from one place. The navigator walks it.
	/// </summary>
	public sealed class ScanSnapshot {
		/// <summary>The place distances were measured and sorted from.</summary>
		public ScanPos Origin;
		/// <summary>A search result: one category, frozen until the player leaves it.</summary>
		public bool IsSearch;
		public List<SnapCategory> Categories = new List<SnapCategory>();
	}

	/// <summary>
	/// Builds a snapshot from a flat list of entries.
	///
	/// Order: instances of an item by distance, then sort key, then place. Items of a subcategory by
	/// their nearest instance. Subcategories and categories in the taxonomy's order, "all" first, the
	/// player's own categories before the rest.
	///
	/// The "all" subcategory holds the same item objects as the named subcategories, so an item that
	/// empties out leaves both at once (<see cref="PruneInstance"/>). A category with no named
	/// subcategories takes entries whose subcategory is "all" straight into it.
	/// </summary>
	public static class ScanSnap {
		private static readonly ScanLabel AllLabel = ScanLabel.Key("scanner.sub.all");

		private static SnapSubcategory NewSub(string key, ScanLabel label)
			=> new SnapSubcategory { Key = key, Label = label };

		private static SnapCategory NewCategory(ScanCategoryDef def) {
			var category = new SnapCategory {
				Key = def.Key,
				Label = def.Label,
				Resort = def.Resort,
				AutoMove = def.AutoMove,
				SubsByKey = new Dictionary<string, SnapSubcategory>(),
			};
			category.Subcategories.Add(NewSub(ScanTaxonomy.All, AllLabel));
			foreach (var sub in def.Subcategories) category.Subcategories.Add(NewSub(sub.Key, sub.Label));
			foreach (var sub in category.Subcategories) category.SubsByKey[sub.Key] = sub;
			return category;
		}

		private static string ItemId(ScanEntry entry) => entry.ItemKey ?? entry.ItemName ?? "";

		// One entry into (category, subcategory): find or make the item, add an instance, and share
		// a new item into the category's "all".
		private static void PlaceEntry(SnapCategory category, SnapSubcategory sub, ScanEntry entry, int distance) {
			var instance = new SnapInstance { Entry = entry, Key = entry.Key, Position = entry.Position, Distance = distance };
			string id = ItemId(entry);
			if (!sub.ItemsById.TryGetValue(id, out var item)) {
				item = new SnapItem { Name = entry.ItemName };
				sub.ItemsById[id] = item;
				sub.Items.Add(item);
				// A resorted category fills its own "all": sharing would list a thing once for
				// every ranking it appears in.
				if (sub.Key != ScanTaxonomy.All && !category.Resort) category.Subcategories[0].Items.Add(item);
			}
			item.Instances.Add(instance);
		}

		// One of the player's own categories: "all", then a subcategory per selector, then one per
		// keyword.
		private static SnapCategory NewCustomCategory(ScanCustomDef def) {
			var category = new SnapCategory {
				Key = def.Key,
				Label = ScanLabel.Text(def.Name ?? ""),
				Matchers = new List<CustomMatcher>(),
			};
			category.Subcategories.Add(NewSub(ScanTaxonomy.All, AllLabel));
			foreach (var selector in def.Selectors) {
				var sub = NewSub(selector.Category + ":" + selector.Subcategory, selector.Label);
				category.Subcategories.Add(sub);
				string matchCategory = selector.Category, matchSub = selector.Subcategory;
				category.Matchers.Add(new CustomMatcher {
					Sub = sub,
					Matches = (entry, name, alias) => entry.Category == matchCategory
						&& (matchSub == ScanTaxonomy.All || entry.Subcategory == matchSub),
				});
			}
			foreach (string keyword in def.Keywords) {
				var sub = NewSub("kw:" + keyword, ScanLabel.Text(keyword));
				category.Subcategories.Add(sub);
				string lowerKeyword = keyword.ToLowerInvariant();
				category.Matchers.Add(new CustomMatcher {
					Sub = sub,
					Matches = (entry, name, alias) => MatchTier(name, lowerKeyword) >= 0
						|| (alias != null && MatchTier(alias, lowerKeyword) >= 0),
				});
			}
			return category;
		}

		/// <summary>How well a lowercased name matches a lowercased query: the type-ahead search's
		/// tiers, 0 best, -1 for no match.</summary>
		public static int MatchTier(string lowerName, string lowerQuery)
			=> TypeAheadSearch.MatchTier(lowerName ?? "", lowerQuery ?? "", out _);

		// One entry into a custom category. Each matched subcategory keeps its own item per name, so
		// it lists only what matched it. "All" lists the entry once however many matched.
		private static void PlaceCustom(SnapCategory category, List<SnapSubcategory> matched, ScanEntry entry, int distance) {
			if (matched.Count == 0) return;
			var instance = new SnapInstance { Entry = entry, Key = entry.Key, Position = entry.Position, Distance = distance };
			string id = ItemId(entry);
			foreach (var sub in matched) {
				if (!sub.ItemsById.TryGetValue(id, out var item)) {
					item = new SnapItem { Name = entry.ItemName };
					sub.ItemsById[id] = item;
					sub.Items.Add(item);
				}
				item.Instances.Add(instance);
			}
			var all = category.Subcategories[0];
			if (!all.ItemsById.TryGetValue(id, out var allItem)) {
				allItem = new SnapItem { Name = entry.ItemName };
				all.ItemsById[id] = allItem;
				all.Items.Add(allItem);
			}
			allItem.Instances.Add(instance);
		}

		/// <summary>The order of instances: nearest first, then sort key, then place.</summary>
		public static int CompareInstances(SnapInstance a, SnapInstance b) {
			if (a.Distance != b.Distance) return a.Distance.CompareTo(b.Distance);
			if (a.Entry.SortKey != b.Entry.SortKey) return a.Entry.SortKey.CompareTo(b.Entry.SortKey);
			return ScanPos.Compare(a.Entry.Position, b.Entry.Position);
		}

		// List.Sort is not stable; items at the same distance must keep the order they arrived in,
		// so the list does not shuffle between two rebuilds.
		internal static void StableSort<T>(List<T> list, Comparison<T> compare) {
			if (list.Count < 2) return;
			var indexed = new List<KeyValuePair<int, T>>(list.Count);
			for (int i = 0; i < list.Count; i++) indexed.Add(new KeyValuePair<int, T>(i, list[i]));
			indexed.Sort((a, b) => {
				int result = compare(a.Value, b.Value);
				return result != 0 ? result : a.Key.CompareTo(b.Key);
			});
			for (int i = 0; i < list.Count; i++) list[i] = indexed[i].Value;
		}

		private static void Sort(ScanSnapshot snapshot) {
			foreach (var category in snapshot.Categories) {
				bool resort = category.Resort;
				foreach (var sub in category.Subcategories) {
					foreach (var item in sub.Items) StableSort(item.Instances, CompareInstances);
					StableSort(sub.Items, (a, b) => {
						if (resort) {
							// Highest sort key first; nearest breaks a tie.
							double ka = a.Instances[0].Entry.SortKey, kb = b.Instances[0].Entry.SortKey;
							if (ka != kb) return kb.CompareTo(ka);
						}
						return a.Instances[0].Distance.CompareTo(b.Instances[0].Distance);
					});
				}
			}
		}

		/// <summary>Build a snapshot of <paramref name="entries"/> sorted from <paramref name="origin"/>.
		/// An entry whose category or subcategory the taxonomy does not have is dropped and reported
		/// through <paramref name="warn"/>.</summary>
		public static ScanSnapshot Build(ScanTaxonomy taxonomy, IEnumerable<ScanEntry> entries, ScanPos origin,
			IScanGeometry geometry, IReadOnlyList<ScanCustomDef> customDefs = null, Action<string> warn = null) {
			var byKey = new Dictionary<string, SnapCategory>();
			var real = new List<SnapCategory>();
			foreach (var def in taxonomy.Categories) {
				var category = NewCategory(def);
				real.Add(category);
				byKey[category.Key] = category;
			}
			var custom = new List<SnapCategory>();
			if (customDefs != null)
				foreach (var def in customDefs) custom.Add(NewCustomCategory(def));

			var matched = new List<SnapSubcategory>();
			foreach (var entry in entries) {
				if (entry == null) continue;
				if (entry.Category == null || !byKey.TryGetValue(entry.Category, out var category)) {
					warn?.Invoke("entry with unknown category '" + entry.Category + "' from backend " + entry.Backend?.Name);
					continue;
				}
				if (entry.Subcategory == null || !category.SubsByKey.TryGetValue(entry.Subcategory, out var sub)) {
					warn?.Invoke("entry with unknown subcategory '" + entry.Subcategory + "' under '" + entry.Category + "'");
					continue;
				}
				int distance = geometry.Distance(origin, entry.Position);
				PlaceEntry(category, sub, entry, distance);
				// Mirror into every custom category the entry matches. Not from a resorted
				// category: its things appear once per ranking, and a custom view sorted by
				// distance would throw the ranking away.
				if (category.Resort || custom.Count == 0) continue;
				string lowerName = (entry.ItemName ?? "").ToLowerInvariant();
				string lowerAlias = entry.InstanceName?.ToLowerInvariant();
				foreach (var customCategory in custom) {
					matched.Clear();
					foreach (var matcher in customCategory.Matchers)
						if (matcher.Matches(entry, lowerName, lowerAlias)) matched.Add(matcher.Sub);
					PlaceCustom(customCategory, matched, entry, distance);
				}
			}

			var snapshot = new ScanSnapshot { Origin = origin };
			snapshot.Categories.AddRange(custom);
			snapshot.Categories.AddRange(real);
			Sort(snapshot);

			// The build helpers would keep pruned items alive.
			foreach (var category in snapshot.Categories) {
				category.SubsByKey = null;
				category.Matchers = null;
				foreach (var sub in category.Subcategories) sub.ItemsById = null;
			}
			return snapshot;
		}

		/// <summary>Where the instance with <paramref name="key"/> is in a snapshot. The hinted
		/// category and subcategory are searched first, so a player in a named subcategory stays in
		/// it although "all" holds the same thing. False when it is nowhere.</summary>
		public static bool Locate(ScanSnapshot snapshot, string key, int hintCategory, int hintSub,
			out int categoryIndex, out int subIndex, out int itemIndex, out int instanceIndex) {
			categoryIndex = subIndex = itemIndex = instanceIndex = -1;
			if (hintCategory >= 0 && hintCategory < snapshot.Categories.Count && hintSub >= 0) {
				var category = snapshot.Categories[hintCategory];
				if (hintSub < category.Subcategories.Count
					&& FindIn(category.Subcategories[hintSub], key, out itemIndex, out instanceIndex)) {
					categoryIndex = hintCategory;
					subIndex = hintSub;
					return true;
				}
			}
			for (int c = 0; c < snapshot.Categories.Count; c++) {
				var category = snapshot.Categories[c];
				for (int s = 0; s < category.Subcategories.Count; s++) {
					if (c == hintCategory && s == hintSub) continue;
					if (FindIn(category.Subcategories[s], key, out itemIndex, out instanceIndex)) {
						categoryIndex = c;
						subIndex = s;
						return true;
					}
				}
			}
			return false;
		}

		private static bool FindIn(SnapSubcategory sub, string key, out int itemIndex, out int instanceIndex) {
			for (int i = 0; i < sub.Items.Count; i++) {
				var instances = sub.Items[i].Instances;
				for (int n = 0; n < instances.Count; n++) {
					if (instances[n].Key == key) {
						itemIndex = i;
						instanceIndex = n;
						return true;
					}
				}
			}
			itemIndex = instanceIndex = -1;
			return false;
		}

		/// <summary>Drop one instance. An item left empty is removed from its subcategory and from
		/// every other subcategory of the category that holds the same item object.</summary>
		public static void PruneInstance(ScanSnapshot snapshot, int categoryIndex, int subIndex, int itemIndex, int instanceIndex) {
			if (categoryIndex < 0 || categoryIndex >= snapshot.Categories.Count) return;
			var category = snapshot.Categories[categoryIndex];
			if (subIndex < 0 || subIndex >= category.Subcategories.Count) return;
			var sub = category.Subcategories[subIndex];
			if (itemIndex < 0 || itemIndex >= sub.Items.Count) return;
			var item = sub.Items[itemIndex];
			if (instanceIndex < 0 || instanceIndex >= item.Instances.Count) return;
			item.Instances.RemoveAt(instanceIndex);
			if (item.Instances.Count > 0) return;
			foreach (var other in category.Subcategories) {
				for (int i = other.Items.Count - 1; i >= 0; i--) {
					if (ReferenceEquals(other.Items[i], item)) {
						other.Items.RemoveAt(i);
						break;
					}
				}
			}
		}
	}
}
