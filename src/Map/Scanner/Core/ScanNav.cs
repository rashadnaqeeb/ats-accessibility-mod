using System;
using System.Collections.Generic;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// The scanner's navigator, ported from the Civ V mod's ScannerNav: the four positions
	/// (category, subcategory, item, instance), the current snapshot, and the place the cursor was
	/// before the last jump. Every scanner key is one method here, and each answers the line to
	/// speak.
	///
	/// When the list is rebuilt:
	/// - Every key rebuilds the snapshot from the backends, so nothing spoken is stale.
	/// - Changing category or subcategory, and a search, measure and sort from where the cursor is
	///   now, and land at the front of the new list.
	/// - Every other key keeps the place distances were sorted from, and finds the thing the player
	///   was on again by its key, so a rebuild never moves them off it. When the thing is gone, the
	///   place it had is kept (<see cref="Gap"/>): the next step goes on from there.
	/// - A search result is frozen. Changing category leaves it and rebuilds from the cursor.
	///
	/// Index -1 for item or instance means "before the first". The next step lands on the first
	/// (or last), not past it.
	/// </summary>
	public sealed class ScanNav {
		private readonly ScanTaxonomy _taxonomy;
		private readonly IScanGeometry _geometry;
		private readonly IScanHost _host;
		private readonly IScanText _text;
		private readonly List<IScanBackend> _backends = new List<IScanBackend>();

		private int _category;
		private int _sub;
		private int _item = -1;
		private int _instance = -1;
		private ScanSnapshot _snapshot;
		private ScanPos? _preJump;
		// Where the last auto-move put the cursor.
		private ScanPos? _autoMovedTo;
		// The key of the category the player was in when a search began: leaving the search cycles
		// from there.
		private string _preSearchCategory;
		// Set while the scanner is on nothing because the thing it was on is gone.
		private Gap _gap;

		/// <summary>The place in the list of a thing that is gone: its item, and its indexes.</summary>
		private sealed class Gap {
			public string ItemName;
			public ScanEntry Entry;
			public int Item;
			public int Instance;

			/// <summary>The index to step from, in a list that now has <paramref name="count"/>
			/// elements, so that the step lands on the gap's neighbour in that direction.</summary>
			public static int Beside(int index, int count, int direction)
				=> Math.Min(index, count) - (direction > 0 ? 1 : 0);
		}

		public ScanNav(ScanTaxonomy taxonomy, IScanGeometry geometry, IScanHost host, IScanText text) {
			_taxonomy = taxonomy ?? throw new ArgumentNullException(nameof(taxonomy));
			_geometry = geometry ?? throw new ArgumentNullException(nameof(geometry));
			_host = host ?? throw new ArgumentNullException(nameof(host));
			_text = text ?? throw new ArgumentNullException(nameof(text));
		}

		public ScanTaxonomy Taxonomy => _taxonomy;
		public IScanGeometry Geometry => _geometry;

		/// <summary>Add a source of things. Backends are scanned in the order they were added.</summary>
		public void AddBackend(IScanBackend backend) {
			if (backend == null) throw new ArgumentNullException(nameof(backend));
			_backends.Add(backend);
		}

		// ---- state, for the host and the tests ----

		public ScanSnapshot Snapshot => _snapshot;
		public int CategoryIndex => _category;
		public int SubcategoryIndex => _sub;
		public int ItemIndex => _item;
		public int InstanceIndex => _instance;
		public ScanPos? PreJump => _preJump;
		public string PreSearchCategory => _preSearchCategory;

		/// <summary>The entry the scanner is on, or null. Not validated: it is what was last spoken.</summary>
		public ScanEntry CurrentEntry => CurrentInstance()?.Entry;

		// ---- the current position ----

		private SnapCategory CurrentCategory() {
			if (_snapshot == null || _category < 0 || _category >= _snapshot.Categories.Count) return null;
			return _snapshot.Categories[_category];
		}

		private SnapSubcategory CurrentSub() {
			var category = CurrentCategory();
			if (category == null || _sub < 0 || _sub >= category.Subcategories.Count) return null;
			return category.Subcategories[_sub];
		}

		private SnapItem CurrentItem() {
			var sub = CurrentSub();
			if (sub == null || _item < 0 || _item >= sub.Items.Count) return null;
			return sub.Items[_item];
		}

		private SnapInstance CurrentInstance() {
			var item = CurrentItem();
			if (item == null || _instance < 0 || _instance >= item.Instances.Count) return null;
			return item.Instances[_instance];
		}

		private bool IsSearch => _snapshot != null && _snapshot.IsSearch;

		// The player's own categories come first, so adding or removing one renumbers the rest.
		// A category is therefore found again by its key, never trusted by its old index.
		private int CategoryIndexByKey(string key) {
			if (_snapshot == null || key == null) return -1;
			for (int i = 0; i < _snapshot.Categories.Count; i++)
				if (_snapshot.Categories[i].Key == key) return i;
			return -1;
		}

		private void ReanchorCategory(string key) {
			int index = CategoryIndexByKey(key);
			if (index >= 0) {
				_category = index;
				return;
			}
			int count = _snapshot.Categories.Count;
			if (_category >= count) _category = count - 1;
			if (_category < 0) _category = 0;
		}

		// The front of the current subcategory.
		private void LandOnCurrentSub() {
			_gap = null;
			var sub = CurrentSub();
			if (sub != null && sub.Items.Count > 0) {
				_item = 0;
				_instance = sub.Items[0].Instances.Count > 0 ? 0 : -1;
			} else {
				_item = -1;
				_instance = -1;
			}
		}

		private void SnapToCategoryFront() {
			_sub = 0;
			LandOnCurrentSub();
		}

		// ---- building ----

		// Every backend's entries.
		private List<ScanEntry> Gather() {
			var entries = new List<ScanEntry>();
			foreach (var backend in _backends) {
				try {
					var found = backend.Scan();
					if (found == null) continue;
					foreach (var entry in found)
						if (entry != null) entries.Add(entry);
				} catch (Exception e) {
					_host.Error("backend '" + backend.Name + "' Scan failed: " + e);
				}
			}
			return entries;
		}

		private ScanPos CursorOrDefault() => _host.Cursor ?? default(ScanPos);

		private void Rebuild(ScanPos origin) {
			_snapshot = ScanSnap.Build(_taxonomy, Gather(), origin, _geometry, _host.CustomCategories(), _host.Error);
		}

		// Rebuild and stay on the thing the player was on. The place distances are sorted from is
		// kept, so they do not drift with a cursor that auto-move has put on the entry itself. A thing
		// that is gone leaves a gap.
		//
		// On the very first build the scanner skips forward to the first category that has anything:
		// the first one may well be empty. Later an emptied category stays put and says "empty".
		private void RebuildAndLocate() {
			if (IsSearch) return;
			bool first = _snapshot == null;
			string category = CurrentCategory()?.Key;
			string itemName = CurrentItem()?.Name;
			var instance = CurrentInstance();
			Rebuild(first ? CursorOrDefault() : _snapshot.Origin);
			if (instance != null) {
				if (ScanSnap.Locate(_snapshot, instance.Key, CategoryIndexByKey(category), _sub,
						out int c, out int s, out int i, out int n)) {
					_category = c;
					_sub = s;
					_item = i;
					_instance = n;
					return;
				}
				_gap = new Gap { ItemName = itemName, Entry = instance.Entry, Item = _item, Instance = _instance };
			}
			ReanchorCategory(category);
			_item = -1;
			_instance = -1;
			if (first) {
				var categories = _snapshot.Categories;
				int count = categories.Count;
				if (count > 0) {
					int start = _category < 0 || _category >= count ? 0 : _category;
					for (int step = 0; step < count; step++) {
						int index = (start + step) % count;
						if (CategoryHasItems(categories[index])) {
							_category = index;
							_sub = 0;
							break;
						}
					}
				}
			}
		}

		// Rebuild from where the cursor is now, leaving a search for the category it began in. Item
		// and instance are left "before the first"; the caller decides where to land.
		private void RebuildFromCursor() {
			string previous = IsSearch ? _preSearchCategory : CurrentCategory()?.Key;
			Rebuild(CursorOrDefault());
			ReanchorCategory(previous);
			_item = -1;
			_instance = -1;
			_gap = null;
		}

		// Ask the backend whether the current instance is still there. If not, drop it and land on
		// what is left, and ask again: the next one may be gone too.
		private void EnsureCurrentInstanceValid() {
			while (true) {
				var instance = CurrentInstance();
				if (instance == null) return;
				var entry = instance.Entry;
				bool valid;
				try {
					valid = entry.Backend == null || entry.Backend.Validate(entry, _host.Cursor);
				} catch (Exception e) {
					_host.Error("backend '" + entry.Backend?.Name + "' Validate failed: " + e);
					return;
				}
				if (valid) {
					instance.Position = entry.Position; // a backend may have moved it
					return;
				}
				ScanSnap.PruneInstance(_snapshot, _category, _sub, _item, _instance);
				// An emptied item was removed from the list, so the index now names its successor.
				var item = CurrentItem();
				if (item == null || item.Instances.Count == 0) {
					var sub = CurrentSub();
					if (sub == null || sub.Items.Count == 0) {
						_item = -1;
						_instance = -1;
						return;
					}
					if (_item >= sub.Items.Count) _item = sub.Items.Count - 1;
					if (_item < 0) _item = 0;
					_instance = sub.Items[_item].Instances.Count > 0 ? 0 : -1;
				} else if (_instance >= item.Instances.Count) {
					_instance = item.Instances.Count - 1;
				}
			}
		}

		// ---- speech ----

		// Where distance and direction are spoken from. With auto-move the cursor sits on the entry
		// after every step, so the snapshot's origin is used: it is what the list is sorted from.
		// Without, the live cursor: walking towards an entry counts the distance down.
		private ScanPos ReadoutOrigin() {
			if (_host.AutoMove) return _snapshot.Origin;
			return _host.Cursor ?? _snapshot.Origin;
		}

		private string DirectionFor(ScanPos from, ScanPos to)
			=> _host.CompassDirection ? _geometry.CompassString(from, to) : _geometry.DirectionString(from, to);

		// "name. direction. [coordinates.] n of m". The count is kept although menus do not speak
		// one: "Woodcutters' Camp, 1 of 3" says there are three and this is the nearest.
		private string FormatInstance(SnapInstance instance, int index, int count) {
			var origin = ReadoutOrigin();
			string direction = origin == instance.Position
				? _text.Text("scanner.here")
				: DirectionFor(origin, instance.Position);
			string position = _text.Text("scanner.count", new { index, total = count });
			string name = NameOf(instance.Entry);
			if (_host.Coordinates) {
				string coordinates = _geometry.CoordinateString(instance.Position);
				if (!string.IsNullOrEmpty(coordinates))
					return name + ". " + direction + ". " + coordinates + ". " + position;
			}
			return name + ". " + direction + ". " + position;
		}

		private string NameOf(ScanEntry entry) {
			try {
				string name = entry.Backend?.FormatName(entry);
				if (!string.IsNullOrEmpty(name)) return name;
			} catch (Exception e) {
				_host.Error("backend '" + entry.Backend?.Name + "' FormatName failed: " + e);
			}
			return entry.ItemName ?? "";
		}

		private string Empty() => _text.Text("scanner.empty");

		/// <summary>The line for a key that needs an entry while the scanner is on none.</summary>
		public string NoEntry() => _gap != null ? _text.Text("scanner.gone") : Empty();

		private string AnnounceCurrent() {
			var item = CurrentItem();
			var instance = CurrentInstance();
			if (item == null || instance == null) return Empty();
			_host.Beep(ReadoutOrigin(), instance.Position);
			return FormatInstance(instance, _instance + 1, item.Instances.Count);
		}

		private string AnnounceWithLabel(ScanLabel label) => label.Resolve(_text) + ". " + AnnounceCurrent();

		// Auto-move: put the cursor on the current instance, silently. The step's own line already
		// says what and where.
		private void AutoMoveIfEnabled() {
			if (!_host.AutoMove) return;
			var instance = CurrentInstance();
			if (instance == null) return;
			var cursor = _host.Cursor;
			if (cursor == null || cursor.Value == instance.Position) return;
			// A cursor still where the last auto-move left it is in the middle of a walk: Backspace
			// goes back to where the walk began, not one entry back. (The Civ V mod goes one back.)
			if (_autoMovedTo == null || cursor.Value != _autoMovedTo.Value) _preJump = cursor;
			_autoMovedTo = instance.Position;
			_host.MoveTo(instance.Position);
		}

		// ---- stepping ----

		/// <summary>Whether the last step went round from one end of its list to the other. The
		/// caller clears it before a key and plays the wrap sound after.</summary>
		public bool Wrapped;

		private int Wrap(int index, int count, int direction) {
			if (count <= 0) return -1;
			index += direction;
			if (index < 0) { index = count - 1; Wrapped = true; }
			if (index >= count) { index = 0; Wrapped = true; }
			return index;
		}

		private static int StepFromNone(int direction, int count) => direction < 0 ? count - 1 : 0;

		// "All" shares every item of the category, so it alone says whether there is anything.
		private static bool CategoryHasItems(SnapCategory category)
			=> category.Subcategories.Count > 0 && category.Subcategories[0].Items.Count > 0;

		// The next element from start in a direction, wrapping, that passes. -1 when none does.
		// Categories and subcategories step this way, so an empty one is never landed on while a
		// neighbour has something.
		private int NextMatching<T>(List<T> list, int start, int direction, Func<T, bool> passes) {
			int count = list.Count;
			if (count <= 0) return -1;
			int index = start;
			bool round = false;
			for (int step = 0; step < count; step++) {
				index += direction;
				// From no place (-1) the first step is no wrap.
				if (index < 0) { index = count - 1; round = start >= 0; }
				if (index >= count) { index = 0; round = start >= 0; }
				if (passes(list[index])) {
					if (round) Wrapped = true;
					return index;
				}
			}
			return -1;
		}

		/// <summary>Next or previous category that has anything. Measures from the cursor, lands at
		/// the front of the category's "all". From a search result this leaves the search.</summary>
		public string CycleCategory(int direction) {
			// The very first scanner key on a map: forward lands on the first category, not the
			// second. (The Civ V mod steps from the first, and so never says it until the cycle
			// comes round.)
			bool first = _snapshot == null;
			RebuildFromCursor();
			int from = first && direction > 0 ? -1 : _category;
			int index = NextMatching(_snapshot.Categories, from, direction, CategoryHasItems);
			if (index < 0) return Empty();
			_category = index;
			SnapToCategoryFront();
			EnsureCurrentInstanceValid();
			AutoMoveIfEnabled();
			return AnnounceWithLabel(CurrentCategory().Label);
		}

		/// <summary>Next or previous subcategory that has anything. Measures from the cursor.</summary>
		public string CycleSubcategory(int direction) {
			if (IsSearch) {
				// A search result is frozen: step its subcategories without rebuilding.
				_item = -1;
				_instance = -1;
			} else {
				RebuildFromCursor();
			}
			var category = CurrentCategory();
			if (category == null) return Empty();
			int index = NextMatching(category.Subcategories, _sub, direction, sub => sub.Items.Count > 0);
			if (index < 0) return Empty();
			_sub = index;
			LandOnCurrentSub();
			EnsureCurrentInstanceValid();
			AutoMoveIfEnabled();
			return AnnounceWithLabel(CurrentSub().Label);
		}

		/// <summary>Next or previous item of the subcategory, landing on its nearest instance.</summary>
		public string CycleItem(int direction) {
			RebuildAndLocate();
			var sub = CurrentSub();
			if (sub == null || sub.Items.Count == 0) return Empty();
			if (_gap != null) {
				_item = sub.Items.FindIndex(i => i.Name == _gap.ItemName);
				if (_item < 0) _item = Gap.Beside(_gap.Item, sub.Items.Count, direction);
				_gap = null;
			}
			_item = _item < 0 ? StepFromNone(direction, sub.Items.Count) : Wrap(_item, sub.Items.Count, direction);
			var item = CurrentItem();
			_instance = item != null && item.Instances.Count > 0 ? 0 : -1;
			EnsureCurrentInstanceValid();
			AutoMoveIfEnabled();
			return AnnounceCurrent();
		}

		/// <summary>Next or previous instance of the item.</summary>
		public string CycleInstance(int direction) {
			RebuildAndLocate();
			if (_gap != null) _item = CurrentSub()?.Items.FindIndex(i => i.Name == _gap.ItemName) ?? -1;
			var item = CurrentItem();
			if (item == null || item.Instances.Count == 0) return NoEntry();
			if (_gap != null) {
				_instance = Gap.Beside(_gap.Instance, item.Instances.Count, direction);
				_gap = null;
			}
			_instance = _instance < 0 ? StepFromNone(direction, item.Instances.Count) : Wrap(_instance, item.Instances.Count, direction);
			EnsureCurrentInstanceValid();
			AutoMoveIfEnabled();
			return AnnounceCurrent();
		}

		/// <summary>Home: put the cursor on the current entry and answer what the cursor reads there,
		/// or "here" when it is on it already.</summary>
		public string JumpToEntry() {
			RebuildAndLocate();
			ValidateForEntryKey();
			var instance = CurrentInstance();
			if (instance != null) return JumpCursorTo(instance.Position);
			var still = StillThere();
			return still != null ? JumpCursorTo(still.Value) : NoEntry();
		}

		// Home and End are about the thing the scanner is on, never its neighbour. Where the list
		// was just rebuilt, a thing that is gone has left a gap already. A search result is never
		// rebuilt, so there it is found out only here: it leaves the same gap.
		private void ValidateForEntryKey() {
			var before = CurrentInstance();
			if (before == null) return;
			int item = _item, instance = _instance;
			string name = CurrentItem()?.Name;
			EnsureCurrentInstanceValid();
			if (ReferenceEquals(before, CurrentInstance())) return;
			_gap = new Gap { ItemName = name, Entry = before.Entry, Item = item, Instance = instance };
			_item = -1;
			_instance = -1;
		}

		// Where the thing the scanner was on is, when it has left the list but not the map.
		private ScanPos? StillThere() {
			var entry = _gap?.Entry;
			if (!(entry?.Backend is IScanStillThere backend)) return null;
			try {
				return backend.StillAt(entry);
			} catch (Exception e) {
				_host.Error("backend '" + entry.Backend.Name + "' StillAt failed: " + e);
				return null;
			}
		}

		/// <summary>End: distance and direction from the cursor to the current entry. Always as
		/// steps along the axes, whatever the compass setting says: this is the precise answer.</summary>
		public string DistanceFromCursor() {
			RebuildAndLocate();
			ValidateForEntryKey();
			var instance = CurrentInstance();
			var target = instance != null ? instance.Position : StillThere();
			if (target == null) return NoEntry();
			var cursor = _host.Cursor;
			if (cursor == null) return "";
			if (cursor.Value == target.Value) return _text.Text("scanner.here");
			_host.Beep(cursor.Value, target.Value);
			return _geometry.DirectionString(cursor.Value, target.Value);
		}

		/// <summary>Jump the cursor somewhere it can come back from with Backspace. "Here" when it
		/// is there already, and the earlier return place is then kept.</summary>
		public string JumpCursorTo(ScanPos position) {
			var cursor = _host.Cursor;
			if (cursor != null && cursor.Value == position) return _text.Text("scanner.here");
			if (cursor != null) _preJump = cursor;
			return _host.JumpTo(position);
		}

		/// <summary>Backspace: put the cursor back where it was before the last jump.</summary>
		public string ReturnToPreJump() {
			if (_preJump == null) return _text.Text("scanner.jump.no_return");
			var position = _preJump.Value;
			_preJump = null;
			return _host.JumpTo(position);
		}

		/// <summary>Search for a name across every category and install the matches as the current
		/// list. Answers the line to speak.</summary>
		public string ApplySearch(string query) {
			if (string.IsNullOrEmpty(query)) return _text.Text("scanner.search.no_match", new { query = query ?? "" });
			var origin = CursorOrDefault();
			var snapshot = ScanSearch.Build(_taxonomy, Gather(), query, origin, _geometry, _host.Error);
			if (snapshot == null) return _text.Text("scanner.search.no_match", new { query });
			// A second search from inside a search keeps the first one's way back.
			if (!IsSearch) _preSearchCategory = CurrentCategory()?.Key;
			_snapshot = snapshot;
			_category = 0;
			SnapToCategoryFront();
			EnsureCurrentInstanceValid();
			AutoMoveIfEnabled();
			return AnnounceWithLabel(CurrentCategory().Label);
		}
	}
}
