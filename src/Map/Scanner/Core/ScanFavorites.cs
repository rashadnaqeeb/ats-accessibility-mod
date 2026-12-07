using System;
using System.Collections.Generic;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>A flat store of named values, where the player's own categories are kept. The
	/// module backs it with one saved setting per map; a test with a dictionary.</summary>
	public interface IScanPrefs {
		bool GetBool(string key, bool fallback);
		void SetBool(string key, bool value);
		int GetInt(string key, int fallback);
		void SetInt(string key, int value);
		string GetString(string key, string fallback);
		void SetString(string key, string value);
	}

	/// <summary>One of the player's own categories.</summary>
	public sealed class ScanCustomGroup {
		/// <summary>Never reused, so a deleted category's picks cannot turn up in a later one.</summary>
		public int Id;
		public string Name;
		/// <summary>By taxonomy category key: the whole category, or some of its subcategories.</summary>
		public Dictionary<string, ScanCustomSelection> Selection = new Dictionary<string, ScanCustomSelection>();
		public List<string> Keywords = new List<string>();
	}

	public sealed class ScanCustomSelection {
		/// <summary>The whole category as one stop, including what belongs to no named subcategory.</summary>
		public bool All;
		public HashSet<string> Subs = new HashSet<string>();
	}

	/// <summary>
	/// The player's own scanner categories for one map, ported from the Civ V mod's
	/// ScannerFavorites. Each collects a few parts of the taxonomy (whole categories or single
	/// subcategories) and any number of keywords; each part and each keyword is a subcategory of
	/// the custom category. Custom categories come first in the category cycle, sorted by name, and
	/// an empty one is skipped like any empty category.
	///
	/// These are the player's configuration, not game state, so keeping them in memory is right.
	/// </summary>
	public sealed class ScanFavorites {
		public enum KeywordResult { Added, Blank, Duplicate }

		private const string NextIdKey = "ScnCustNextId";

		private readonly ScanTaxonomy _taxonomy;
		private readonly IScanPrefs _prefs;
		private readonly Func<int, string> _defaultName;
		private List<ScanCustomGroup> _groups;
		private int _nextId;

		/// <param name="defaultName">The name a new category gets, from its position counted from 1
		/// ("Custom 3").</param>
		public ScanFavorites(ScanTaxonomy taxonomy, IScanPrefs prefs, Func<int, string> defaultName) {
			_taxonomy = taxonomy ?? throw new ArgumentNullException(nameof(taxonomy));
			_prefs = prefs ?? throw new ArgumentNullException(nameof(prefs));
			_defaultName = defaultName ?? (position => "Custom " + position);
		}

		private static string ActiveKey(int id) => "ScnCustActive:" + id;
		private static string NameKey(int id) => "ScnCustName:" + id;
		private static string SelKey(int id, string category, string sub) => "ScnCustSel:" + id + ":" + category + ":" + sub;
		private static string KeywordCountKey(int id) => "ScnCustKwCount:" + id;
		private static string KeywordKey(int id, int n) => "ScnCustKw:" + id + ":" + n;

		// Sorted by name without regard to case, the id breaking a tie, so the category cycle and
		// the editor's list read in the same order. The lowercased names are compared, as the Civ V
		// mod did: folding to upper case instead would sort "_" after the letters, not before.
		private void SortGroups() {
			_groups.Sort((a, b) => {
				int byName = string.CompareOrdinal((a.Name ?? "").ToLowerInvariant(), (b.Name ?? "").ToLowerInvariant());
				return byName != 0 ? byName : a.Id.CompareTo(b.Id);
			});
		}

		/// <summary>Forget what is in memory: the next use reads the store again.</summary>
		public void Invalidate() => _groups = null;

		private void Hydrate() {
			if (_groups != null) return;
			_nextId = _prefs.GetInt(NextIdKey, 1);
			var groups = new List<ScanCustomGroup>();
			for (int id = 1; id < _nextId; id++) {
				if (!_prefs.GetBool(ActiveKey(id), false)) continue;
				var group = new ScanCustomGroup { Id = id };
				foreach (var category in _taxonomy.Categories) {
					if (_prefs.GetBool(SelKey(id, category.Key, ScanTaxonomy.All), false)) {
						group.Selection[category.Key] = new ScanCustomSelection { All = true };
						continue;
					}
					var selection = new ScanCustomSelection();
					foreach (var sub in category.Subcategories)
						if (_prefs.GetBool(SelKey(id, category.Key, sub.Key), false)) selection.Subs.Add(sub.Key);
					if (selection.Subs.Count > 0) group.Selection[category.Key] = selection;
				}
				group.Name = _prefs.GetString(NameKey(id), _defaultName(groups.Count + 1));
				int count = _prefs.GetInt(KeywordCountKey(id), 0);
				for (int n = 1; n <= count; n++) {
					string keyword = _prefs.GetString(KeywordKey(id, n), "");
					if (!string.IsNullOrEmpty(keyword)) group.Keywords.Add(keyword);
				}
				groups.Add(group);
			}
			_groups = groups;
			SortGroups();
		}

		/// <summary>The categories, sorted by name.</summary>
		public IReadOnlyList<ScanCustomGroup> Groups {
			get { Hydrate(); return _groups; }
		}

		public ScanCustomGroup Find(int id) {
			Hydrate();
			foreach (var group in _groups)
				if (group.Id == id) return group;
			return null;
		}

		/// <summary>Make a new, empty category and answer its id.</summary>
		public int Add() {
			Hydrate();
			int id = _nextId++;
			// The first default name no category has: after "Custom 1" is deleted a new one is not
			// a second "Custom 2".
			string name = null;
			for (int position = 1; position <= _groups.Count + 1; position++) {
				name = _defaultName(position);
				if (!_groups.Exists(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase))) break;
			}
			_groups.Add(new ScanCustomGroup { Id = id, Name = name });
			_prefs.SetInt(NextIdKey, _nextId);
			_prefs.SetBool(ActiveKey(id), true);
			_prefs.SetString(NameKey(id), name);
			SortGroups();
			return id;
		}

		/// <summary>Rename a category. A blank name is refused: it would be spoken as silence.</summary>
		public bool Rename(int id, string name) {
			string trimmed = (name ?? "").Trim();
			if (trimmed.Length == 0) return false;
			var group = Find(id);
			if (group == null) return false;
			group.Name = trimmed;
			_prefs.SetString(NameKey(id), trimmed);
			SortGroups();
			return true;
		}

		public bool Delete(int id) {
			var group = Find(id);
			if (group == null) return false;
			_groups.Remove(group);
			_prefs.SetBool(ActiveKey(id), false);
			_prefs.SetString(NameKey(id), "");
			foreach (var category in _taxonomy.Categories) {
				_prefs.SetBool(SelKey(id, category.Key, ScanTaxonomy.All), false);
				foreach (var sub in category.Subcategories) _prefs.SetBool(SelKey(id, category.Key, sub.Key), false);
			}
			int count = _prefs.GetInt(KeywordCountKey(id), 0);
			for (int n = 1; n <= count; n++) _prefs.SetString(KeywordKey(id, n), "");
			_prefs.SetInt(KeywordCountKey(id), 0);
			return true;
		}

		// ---- what a category collects ----

		/// <summary>Whether the category takes the whole of a taxonomy category.</summary>
		public bool IsAll(int id, string category) {
			var group = Find(id);
			return group != null && group.Selection.TryGetValue(category, out var selection) && selection.All;
		}

		/// <summary>Whether the category takes a subcategory. True for every subcategory while the
		/// whole category is taken.</summary>
		public bool IsSub(int id, string category, string sub) {
			var group = Find(id);
			if (group == null || !group.Selection.TryGetValue(category, out var selection)) return false;
			return selection.All || selection.Subs.Contains(sub);
		}

		public void SetAll(int id, string category, bool on) {
			var group = Find(id);
			var def = _taxonomy.Find(category);
			if (group == null || def == null) return;
			if (on) {
				group.Selection[category] = new ScanCustomSelection { All = true };
				_prefs.SetBool(SelKey(id, category, ScanTaxonomy.All), true);
				// The whole category replaces any picked subcategories.
				foreach (var sub in def.Subcategories) _prefs.SetBool(SelKey(id, category, sub.Key), false);
			} else {
				group.Selection.Remove(category);
				_prefs.SetBool(SelKey(id, category, ScanTaxonomy.All), false);
			}
		}

		public void SetSub(int id, string category, string sub, bool on) {
			var group = Find(id);
			var def = _taxonomy.Find(category);
			if (group == null || def == null) return;
			group.Selection.TryGetValue(category, out var selection);

			// Changing one subcategory while the whole category is taken turns "the whole
			// category" into "every subcategory", then applies the change.
			if (selection != null && selection.All) {
				var subs = new ScanCustomSelection();
				_prefs.SetBool(SelKey(id, category, ScanTaxonomy.All), false);
				foreach (var other in def.Subcategories) {
					bool value = other.Key != sub || on;
					if (value) subs.Subs.Add(other.Key);
					_prefs.SetBool(SelKey(id, category, other.Key), value);
				}
				if (subs.Subs.Count == 0) group.Selection.Remove(category);
				else group.Selection[category] = subs;
				return;
			}

			if (selection == null) {
				selection = new ScanCustomSelection();
				group.Selection[category] = selection;
			}
			if (on) selection.Subs.Add(sub);
			else selection.Subs.Remove(sub);
			_prefs.SetBool(SelKey(id, category, sub), on);
			if (selection.Subs.Count == 0) group.Selection.Remove(category);
		}

		// ---- keywords ----

		private void PersistKeywords(int id, List<string> keywords) {
			for (int n = 0; n < keywords.Count; n++) _prefs.SetString(KeywordKey(id, n + 1), keywords[n]);
			_prefs.SetInt(KeywordCountKey(id), keywords.Count);
		}

		/// <summary>Add a keyword. Blank ones and repeats (whatever their case) are refused.</summary>
		public KeywordResult AddKeyword(int id, string text) {
			string trimmed = (text ?? "").Trim();
			if (trimmed.Length == 0) return KeywordResult.Blank;
			var group = Find(id);
			if (group == null) return KeywordResult.Blank;
			foreach (string keyword in group.Keywords)
				if (string.Equals(keyword, trimmed, StringComparison.OrdinalIgnoreCase)) return KeywordResult.Duplicate;
			group.Keywords.Add(trimmed);
			PersistKeywords(id, group.Keywords);
			return KeywordResult.Added;
		}

		public bool RemoveKeyword(int id, string text) {
			var group = Find(id);
			if (group == null) return false;
			for (int i = 0; i < group.Keywords.Count; i++) {
				if (!string.Equals(group.Keywords[i], text ?? "", StringComparison.OrdinalIgnoreCase)) continue;
				group.Keywords.RemoveAt(i);
				_prefs.SetString(KeywordKey(id, group.Keywords.Count + 1), ""); // the slot that fell off the end
				PersistKeywords(id, group.Keywords);
				return true;
			}
			return false;
		}

		public IReadOnlyList<string> Keywords(int id) => Find(id)?.Keywords ?? (IReadOnlyList<string>)new List<string>();

		// ---- for the snapshot ----

		/// <summary>The categories as the snapshot builder takes them: in name order, each with its
		/// parts in the taxonomy's order, then its keywords in the order they were added.</summary>
		public IReadOnlyList<ScanCustomDef> Defs() {
			Hydrate();
			var defs = new List<ScanCustomDef>(_groups.Count);
			foreach (var group in _groups) {
				var def = new ScanCustomDef { Key = "custom:" + group.Id, Name = group.Name };
				foreach (var category in _taxonomy.Categories) {
					if (!group.Selection.TryGetValue(category.Key, out var selection)) continue;
					if (selection.All) {
						def.Selectors.Add(new ScanSelector { Category = category.Key, Subcategory = ScanTaxonomy.All, Label = category.Label });
						continue;
					}
					foreach (var sub in category.Subcategories)
						if (selection.Subs.Contains(sub.Key))
							def.Selectors.Add(new ScanSelector { Category = category.Key, Subcategory = sub.Key, Label = sub.Label });
				}
				def.Keywords.AddRange(group.Keywords);
				defs.Add(def);
			}
			return defs;
		}
	}
}
