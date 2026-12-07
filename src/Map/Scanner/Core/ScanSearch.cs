using System.Collections.Generic;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// The scanner's search (Ctrl+F): every entry whose name matches the query, as a snapshot of one
	/// category, "search results", whose subcategories are the categories the matches came from.
	/// Items are ordered by how well they match (the type-ahead search's tiers), then by distance.
	/// An entry's <see cref="ScanEntry.InstanceName"/> is matched too, and the better of the two
	/// counts.
	///
	/// The snapshot has the shape <see cref="ScanSnap.Build"/> gives, so the navigator walks it with
	/// no special case. It is frozen: the navigator does not rebuild it, and drops it when the
	/// player changes category.
	/// </summary>
	public static class ScanSearch {
		public const string CategoryKey = "search";

		/// <summary>The matches as a snapshot, or null when the query is empty or nothing matches.</summary>
		public static ScanSnapshot Build(ScanTaxonomy taxonomy, IEnumerable<ScanEntry> entries, string query,
			ScanPos origin, IScanGeometry geometry, System.Action<string> warn = null) {
			if (query == null) return null;
			string lowerQuery = query.Trim().ToLowerInvariant();
			if (lowerQuery.Length == 0) return null;

			// One bucket per category of the taxonomy, in its order.
			var buckets = new Dictionary<string, SnapSubcategory>();
			var ordered = new List<SnapSubcategory>();
			foreach (var def in taxonomy.Categories) {
				var bucket = new SnapSubcategory { Key = def.Key, Label = def.Label };
				buckets[def.Key] = bucket;
				ordered.Add(bucket);
			}

			int matches = 0;
			foreach (var entry in entries) {
				if (entry == null) continue;
				int tier = ScanSnap.MatchTier((entry.ItemName ?? "").ToLowerInvariant(), lowerQuery);
				if (entry.InstanceName != null) {
					int aliasTier = ScanSnap.MatchTier(entry.InstanceName.ToLowerInvariant(), lowerQuery);
					if (aliasTier >= 0 && (tier < 0 || aliasTier < tier)) tier = aliasTier;
				}
				if (tier < 0) continue;
				if (entry.Category == null || !buckets.TryGetValue(entry.Category, out var bucket)) {
					warn?.Invoke("search: entry with unknown category '" + entry.Category + "'");
					continue;
				}
				var instance = new SnapInstance {
					Entry = entry,
					Key = entry.Key,
					Position = entry.Position,
					Distance = geometry.Distance(origin, entry.Position),
				};
				string id = entry.ItemKey ?? entry.ItemName ?? "";
				if (!bucket.ItemsById.TryGetValue(id, out var item)) {
					item = new SnapItem { Name = entry.ItemName, Tier = tier };
					bucket.ItemsById[id] = item;
					bucket.Items.Add(item);
				} else if (tier < item.Tier) {
					// The item keeps its best match.
					item.Tier = tier;
				}
				item.Instances.Add(instance);
				matches++;
			}
			if (matches == 0) return null;

			var all = new SnapSubcategory { Key = ScanTaxonomy.All, Label = ScanLabel.Key("scanner.sub.all") };
			var subs = new List<SnapSubcategory> { all };
			foreach (var bucket in ordered) {
				if (bucket.Items.Count == 0) continue;
				foreach (var item in bucket.Items)
					ScanSnap.StableSort(item.Instances, (a, b) => a.Distance != b.Distance
						? a.Distance.CompareTo(b.Distance)
						: ScanPos.Compare(a.Entry.Position, b.Entry.Position));
				ScanSnap.StableSort(bucket.Items, CompareItems);
				bucket.ItemsById = null;
				all.Items.AddRange(bucket.Items); // the same item objects, as in a normal snapshot
				subs.Add(bucket);
			}
			ScanSnap.StableSort(all.Items, CompareItems);
			all.ItemsById = null;

			var category = new SnapCategory { Key = CategoryKey, Label = ScanLabel.Key("scanner.search.results") };
			category.Subcategories.AddRange(subs);
			var snapshot = new ScanSnapshot { Origin = origin, IsSearch = true };
			snapshot.Categories.Add(category);
			return snapshot;
		}

		private static int CompareItems(SnapItem a, SnapItem b)
			=> a.Tier != b.Tier ? a.Tier.CompareTo(b.Tier) : a.Instances[0].Distance.CompareTo(b.Instances[0].Distance);
	}
}
