using System.Collections.Generic;
using ATSAccessibility.UI;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// Matches names against one query by the type-ahead search's tiers. Thousands of entries share
	/// a few dozen names and a match is costly (accents are folded), so each name is matched once.
	/// </summary>
	internal sealed class NameMatcher {
		private readonly string _lowerQuery;
		private readonly Dictionary<string, int> _tiers = new Dictionary<string, int>();

		public NameMatcher(string query) {
			_lowerQuery = query.ToLowerInvariant();
		}

		/// <summary>How well a name matches: 0 best, -1 for no match.</summary>
		public int Tier(string name) {
			name = name ?? "";
			if (!_tiers.TryGetValue(name, out int tier))
				_tiers[name] = tier = TypeAheadSearch.MatchTier(name.ToLowerInvariant(), _lowerQuery, out _);
			return tier;
		}
	}

	/// <summary>
	/// The scanner's search (Ctrl+F): every entry whose name matches the query, as a snapshot of one
	/// category, "search results", whose subcategories are the categories the matches came from.
	/// Items are ordered by how well they match (the type-ahead search's tiers), then by distance.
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
			query = query.Trim();
			if (query.Length == 0) return null;
			var matcher = new NameMatcher(query);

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
				if (entry == null || entry.SubcategoryOnly) continue;
				int tier = matcher.Tier(entry.ItemName);
				if (tier < 0) continue;
				if (entry.Category == null || !buckets.TryGetValue(entry.Category, out var bucket)) {
					warn?.Invoke("search: entry with unknown category '" + entry.Category + "'");
					continue;
				}
				var made = ScanSnap.Place(bucket, ScanSnap.NewInstance(entry, origin, geometry));
				if (made != null) made.Tier = tier;
				matches++;
			}
			if (matches == 0) return null;

			var all = new SnapSubcategory { Key = ScanTaxonomy.All, Label = ScanLabel.Key("scanner.sub.all") };
			var subs = new List<SnapSubcategory> { all };
			foreach (var bucket in ordered) {
				if (bucket.Items.Count == 0) continue;
				foreach (var item in bucket.Items) ScanSnap.StableSort(item.Instances, ScanSnap.CompareInstances);
				ScanSnap.StableSort(bucket.Items, CompareItems);
				bucket.ItemsByName = null;
				all.Items.AddRange(bucket.Items); // the same item objects, as in a normal snapshot
				subs.Add(bucket);
			}
			ScanSnap.StableSort(all.Items, CompareItems);
			all.ItemsByName = null;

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
