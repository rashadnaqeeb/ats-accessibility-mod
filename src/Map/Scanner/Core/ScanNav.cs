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
	///   was on again by its key, so a rebuild never moves them off it.
	/// - A search result is frozen. Changing category leaves it and rebuilds from the cursor.
	///
	/// Index -1 for item or instance means "before the first": a fresh snapshot, or an item that
	/// emptied out. The next step lands on the first (or last), not past it.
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
		// The category the player was in when a search began: leaving the search cycles from there.
		private int _preSearchCategory = -1;
		private ScanDirection? _direction;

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

		public IReadOnlyList<IScanBackend> Backends => _backends;

		// ---- state, for the host and the tests ----

		public ScanSnapshot Snapshot => _snapshot;
		public int CategoryIndex => _category;
		public int SubcategoryIndex => _sub;
		public int ItemIndex => _item;
		public int InstanceIndex => _instance;
		public ScanPos? PreJump => _preJump;
		public int PreSearchCategory => _preSearchCategory;
		public ScanDirection? Direction => _direction;

		/// <summary>The entry the scanner is on, or null. Not validated: it is what was last spoken.</summary>
		public ScanEntry CurrentEntry => CurrentInstance()?.Entry;

		/// <summary>Forget everything: a new map, or a test starting over.</summary>
		public void Reset() {
			_category = 0;
			_sub = 0;
			_item = -1;
			_instance = -1;
			_snapshot = null;
			_preJump = null;
			_autoMovedTo = null;
			_preSearchCategory = -1;
			_direction = null;
		}

		/// <summary>Drop the direction the scanner is limited to (the setting was turned off).</summary>
		public void ClearDirection() => _direction = null;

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

		// Whether landings move the cursor: the setting, or a category that forces it.
		private bool AutoMoveActive() {
			if (_host.AutoMove) return true;
			var category = CurrentCategory();
			return category != null && category.AutoMove;
		}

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

		// Every backend's entries. With a direction set and an arc origin given, only the entries in
		// that quarter circle from the origin. A search passes no origin: it covers the whole map.
		private List<ScanEntry> Gather(ScanPos? arcOrigin) {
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
			if (_direction == null || arcOrigin == null) return entries;
			var kept = new List<ScanEntry>(entries.Count);
			foreach (var entry in entries)
				if (_geometry.InArc(arcOrigin.Value, entry.Position, _direction.Value)) kept.Add(entry);
			return kept;
		}

		private ScanPos CursorOrDefault() => _host.Cursor ?? default(ScanPos);

		private void Rebuild(ScanPos origin, bool applyArc) {
			var entries = Gather(applyArc ? origin : (ScanPos?)null);
			_snapshot = ScanSnap.Build(_taxonomy, entries, origin, _geometry, _host.CustomCategories(), _host.Error);
		}

		// Rebuild and stay on the thing the player was on. The place distances are sorted from is
		// kept, so they do not drift with a cursor that auto-move has put on the entry itself. With
		// a direction set (and applyArc) the origin follows the cursor instead, so the arc sweeps
		// with it. True when the thing was found again.
		//
		// On the very first build the scanner skips forward to the first category that has anything:
		// the first one may well be empty. Later an emptied category stays put and says "empty".
		private bool RebuildAndLocate(bool applyArc) {
			if (IsSearch) return false;
			bool first = _snapshot == null;
			string key = null, hintKey = null;
			int hintSub = -1;
			var instance = CurrentInstance();
			if (instance != null) {
				key = instance.Key;
				hintSub = _sub;
				hintKey = CurrentCategory()?.Key;
			}
			ScanPos origin = first || (_direction != null && applyArc) ? CursorOrDefault() : _snapshot.Origin;
			Rebuild(origin, applyArc);
			if (key != null && ScanSnap.Locate(_snapshot, key, CategoryIndexByKey(hintKey), hintSub,
					out int c, out int s, out int i, out int n)) {
				_category = c;
				_sub = s;
				_item = i;
				_instance = n;
				return true;
			}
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
			return false;
		}

		// Rebuild from where the cursor is now. Item and instance are left "before the first"; the
		// caller decides where to land.
		private void RebuildFromCursor() {
			string previous = CurrentCategory()?.Key;
			Rebuild(CursorOrDefault(), applyArc: true);
			ReanchorCategory(previous);
			_item = -1;
			_instance = -1;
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
			if (AutoMoveActive()) return _snapshot.Origin;
			return _host.Cursor ?? _snapshot.Origin;
		}

		private string DirectionFor(ScanPos from, ScanPos to)
			=> _host.CompassDirection ? _geometry.CompassString(from, to) : _geometry.DirectionString(from, to);

		// "name. direction. [coordinates.] n of m". The count is kept although menus do not speak
		// one: "Woodcutters' Camp, 1 of 3" says there are three and this is the nearest.
		private string FormatInstance(SnapInstance instance, int index, int count, string groupName) {
			var origin = ReadoutOrigin();
			string direction = origin == instance.Position
				? _text.Text("scanner.here")
				: DirectionFor(origin, instance.Position);
			string position = _text.Text("scanner.count", new { index, total = count });
			string name = NameOf(instance.Entry);
			// An item that groups differently named things (its entries carry a name of their own)
			// leads with the item's name on landing. A live name that merely says more than the
			// item's does not: "Small glade. Small glade, 2 trees deep" would say it twice.
			if (groupName != null && instance.Entry.InstanceName != null && groupName != name) name = groupName + ". " + name;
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
			return entry.InstanceName ?? entry.ItemName ?? "";
		}

		private string Empty() => _text.Text("scanner.empty");

		// withGroupName: a landing that changed the item leads with the item's name when it groups
		// differently named things. A step between instances of one item does not.
		private string AnnounceCurrent(bool withGroupName) {
			var item = CurrentItem();
			var instance = CurrentInstance();
			if (item == null || instance == null) return Empty();
			_host.Beep(ReadoutOrigin(), instance.Position);
			return FormatInstance(instance, _instance + 1, item.Instances.Count, withGroupName ? item.Name : null);
		}

		private string AnnounceWithLabel(ScanLabel label) => label.Resolve(_text) + ". " + AnnounceCurrent(true);

		// Auto-move: put the cursor on the current instance, silently. The step's own line already
		// says what and where.
		private void AutoMoveIfEnabled() {
			if (!AutoMoveActive()) return;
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

		private static int Wrap(int index, int count, int direction) {
			if (count <= 0) return -1;
			index += direction;
			if (index < 0) index = count - 1;
			if (index >= count) index = 0;
			return index;
		}

		private static int StepFromNone(int direction, int count) => direction < 0 ? count - 1 : 0;

		// "All" shares every item of the category, so it alone says whether there is anything.
		private static bool CategoryHasItems(SnapCategory category)
			=> category.Subcategories.Count > 0 && category.Subcategories[0].Items.Count > 0;

		// The next element from start in a direction, wrapping, that passes. -1 when none does.
		// Categories and subcategories step this way, so an empty one is never landed on while a
		// neighbour has something.
		private static int NextMatching<T>(List<T> list, int start, int direction, Func<T, bool> passes) {
			int count = list.Count;
			if (count <= 0) return -1;
			int index = start;
			for (int step = 0; step < count; step++) {
				index += direction;
				if (index < 0) index = count - 1;
				if (index >= count) index = 0;
				if (passes(list[index])) return index;
			}
			return -1;
		}

		private void LeaveSearch() {
			if (!IsSearch) return;
			_category = _preSearchCategory >= 0 ? _preSearchCategory : 0;
			_snapshot = null;
		}

		/// <summary>Next or previous category that has anything. Measures from the cursor, lands at
		/// the front of the category's "all". From a search result this leaves the search.</summary>
		public string CycleCategory(int direction) {
			// The very first scanner key on a map: forward lands on the first category, not the
			// second. (The Civ V mod steps from the first, and so never says it until the cycle
			// comes round.)
			bool first = _snapshot == null && _preSearchCategory < 0 && _category == 0;
			LeaveSearch();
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
			RebuildAndLocate(applyArc: true);
			var sub = CurrentSub();
			if (sub == null || sub.Items.Count == 0) return Empty();
			_item = _item < 0 ? StepFromNone(direction, sub.Items.Count) : Wrap(_item, sub.Items.Count, direction);
			var item = CurrentItem();
			_instance = item != null && item.Instances.Count > 0 ? 0 : -1;
			EnsureCurrentInstanceValid();
			AutoMoveIfEnabled();
			return AnnounceCurrent(true);
		}

		/// <summary>Next or previous instance of the item.</summary>
		public string CycleInstance(int direction) {
			RebuildAndLocate(applyArc: true);
			var item = CurrentItem();
			if (item == null || item.Instances.Count == 0) return Empty();
			_instance = _instance < 0 ? StepFromNone(direction, item.Instances.Count) : Wrap(_instance, item.Instances.Count, direction);
			EnsureCurrentInstanceValid();
			AutoMoveIfEnabled();
			return AnnounceCurrent(false);
		}

		private struct FlatCell {
			public int Item;
			public int Instance;
			public SnapInstance Value;
		}

		// Every instance of every item of a subcategory, in the order instances sort within an item:
		// the walk a per-item walk would be with the item boundaries erased.
		private static List<FlatCell> Flatten(SnapSubcategory sub) {
			var flat = new List<FlatCell>();
			for (int i = 0; i < sub.Items.Count; i++) {
				var instances = sub.Items[i].Instances;
				for (int n = 0; n < instances.Count; n++)
					flat.Add(new FlatCell { Item = i, Instance = n, Value = instances[n] });
			}
			ScanSnap.StableSort(flat, (a, b) => ScanSnap.CompareInstances(a.Value, b.Value));
			return flat;
		}

		private static int FlatIndexOf(List<FlatCell> flat, SnapInstance instance) {
			for (int i = 0; i < flat.Count; i++)
				if (ReferenceEquals(flat[i].Value, instance)) return i;
			return -1;
		}

		// The current instance with its place in the flat walk in place of its place in its item.
		private string AnnounceFlat(List<FlatCell> flat, bool withGroupName) {
			var item = CurrentItem();
			var instance = CurrentInstance();
			if (item == null || instance == null) return Empty();
			int position = FlatIndexOf(flat, instance);
			_host.Beep(ReadoutOrigin(), instance.Position);
			return FormatInstance(instance, position + 1, flat.Count, withGroupName ? item.Name : null);
		}

		/// <summary>
		/// One key for one of the player's own categories (<paramref name="slot"/> counts from 0,
		/// in the order the categories are spoken). Each press steps through everything in the
		/// category, nearest first, ignoring the grouping into items. A cursor that has left the
		/// place the list was sorted from starts the walk again from the cursor; when the nearest
		/// thing is the one the cursor is parked on, the restart steps past it.
		/// </summary>
		public string CycleCustomFlat(int slot, int direction) {
			var defs = _host.CustomCategories();
			if (defs == null || slot < 0 || slot >= defs.Count)
				return _text.Text("scanner.custom.none", new { number = slot + 1 });
			var def = defs[slot];
			LeaveSearch();

			bool atOrigin = false;
			if (_snapshot != null) {
				var cursor = _host.Cursor;
				atOrigin = cursor == null || cursor.Value == _snapshot.Origin;
			}
			var category = CurrentCategory();
			bool continuing = atOrigin && category != null && category.Key == def.Key && _sub == 0 && CurrentInstance() != null;
			if (continuing) {
				RebuildAndLocate(applyArc: true);
				category = CurrentCategory();
				continuing = category != null && category.Key == def.Key && _sub == 0;
			}
			int previousItem = _item;
			if (continuing) {
				var flat = Flatten(CurrentSub());
				if (flat.Count == 0) return Empty();
				int position = FlatIndexOf(flat, CurrentInstance());
				position = position < 0 ? StepFromNone(direction, flat.Count) : Wrap(position, flat.Count, direction);
				_item = flat[position].Item;
				_instance = flat[position].Instance;
			} else {
				// First press, or the cursor has moved: measure from the cursor, land on the nearest.
				string previousKey = null;
				var instance = CurrentInstance();
				if (instance != null && category != null && category.Key == def.Key) previousKey = instance.Key;
				RebuildFromCursor();
				int index = CategoryIndexByKey(def.Key);
				if (index < 0) {
					_host.Error("custom category '" + def.Key + "' missing from the snapshot");
					return _text.Text("scanner.custom.none", new { number = slot + 1 });
				}
				_category = index;
				_sub = 0;
				previousItem = -1;
				var flat = Flatten(CurrentSub());
				if (flat.Count == 0) {
					_item = -1;
					_instance = -1;
					return Empty();
				}
				int position = 0;
				if (previousKey != null && flat[0].Value.Key == previousKey && flat[0].Value.Distance == 0 && flat.Count > 1)
					position = Wrap(0, flat.Count, direction);
				_item = flat[position].Item;
				_instance = flat[position].Instance;
			}
			EnsureCurrentInstanceValid();
			AutoMoveIfEnabled();
			var sub = CurrentSub();
			if (sub == null) return Empty();
			return AnnounceFlat(Flatten(sub), _item != previousItem);
		}

		/// <summary>Home: put the cursor on the current entry and answer what the cursor reads there,
		/// or "here" when it is on it already.</summary>
		public string JumpToEntry() {
			RebuildAndLocate(applyArc: false);
			EnsureCurrentInstanceValid();
			var instance = CurrentInstance();
			if (instance == null) return Empty();
			return JumpCursorTo(instance.Position);
		}

		/// <summary>End: distance and direction from the cursor to the current entry. Always as
		/// steps along the axes, whatever the compass setting says: this is the precise answer.</summary>
		public string DistanceFromCursor() {
			RebuildAndLocate(applyArc: false);
			EnsureCurrentInstanceValid();
			var instance = CurrentInstance();
			if (instance == null) return Empty();
			var cursor = _host.Cursor;
			if (cursor == null) return "";
			if (cursor.Value == instance.Position) return _text.Text("scanner.here");
			_host.Beep(cursor.Value, instance.Position);
			return _geometry.DirectionString(cursor.Value, instance.Position);
		}

		/// <summary>Remember a place for Backspace. For other tools that jump the cursor (bookmarks).</summary>
		public void MarkPreJump(ScanPos position) => _preJump = position;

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
			var snapshot = ScanSearch.Build(_taxonomy, Gather(null), query, origin, _geometry, _host.Error);
			if (snapshot == null) return _text.Text("scanner.search.no_match", new { query });
			// A second search from inside a search keeps the first one's way back.
			if (!IsSearch) _preSearchCategory = _category;
			_snapshot = snapshot;
			_category = 0;
			SnapToCategoryFront();
			EnsureCurrentInstanceValid();
			AutoMoveIfEnabled();
			return AnnounceWithLabel(CurrentCategory().Label);
		}

		/// <summary>Limit the scanner to one direction from the cursor, or lift the limit when that
		/// direction is the active one. Null (nothing to say) while the setting is off.</summary>
		public string SetDirection(ScanDirection direction) {
			if (!_host.DirectionScope) return null;
			LeaveSearch();
			if (_direction == direction) {
				_direction = null;
				// Refresh the unlimited list and stay on the same thing.
				RebuildAndLocate(applyArc: false);
				return _text.Text("scanner.direction.cleared");
			}
			_direction = direction;
			RebuildFromCursor();
			LandOnCurrentSub();
			EnsureCurrentInstanceValid();
			AutoMoveIfEnabled();
			return _text.Text("scanner.direction.set", new { direction = _geometry.DirectionName(direction) })
				+ ". " + AnnounceCurrent(true);
		}

		/// <summary>Rebuild, drop what is gone and announce where the scanner is, without stepping.
		/// For tests of the rebuild itself.</summary>
		public string Refresh() {
			RebuildAndLocate(applyArc: true);
			EnsureCurrentInstanceValid();
			AutoMoveIfEnabled();
			return AnnounceCurrent(true);
		}
	}
}
