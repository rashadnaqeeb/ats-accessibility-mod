using System;
using System.Collections.Generic;
using ATSAccessibility.Input;
using Key = UnityEngine.InputSystem.Key;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// The scanner of one map: the navigator (<see cref="ScanNav"/>) with its taxonomy, backends and
	/// geometry, the map's cursor, the keys, and the player's own categories. The settlement and
	/// the world map each have one (<see cref="Scanners"/>). See <c>docs/scanner.md</c>.
	///
	/// The navigator is made on first use on a loaded map, so the taxonomy can take its labels and
	/// subcategories from the game's own data, and is thrown away when another map is loaded.
	///
	/// Other threads add to a scanner at load, from their RegisterScreens:
	/// <code>
	/// Scanners.Settlement.AddCategory(new ScanCategoryDef("rainpunk", ScanLabel.Bind("rainpunk.scanner")));
	/// Scanners.Settlement.AddBackend(new RainpunkBackend());
	/// </code>
	/// </summary>
	public abstract class MapScanner: IScanHost {
		private readonly List<Func<ScanCategoryDef>> _extraCategories = new List<Func<ScanCategoryDef>>();
		private readonly List<IScanBackend> _extraBackends = new List<IScanBackend>();
		private readonly List<string> _reported = new List<string>();

		private ScanNav _nav;
		private ScanFavorites _favorites;
		private ScanPrefsStore _store;
		private object _navMap;

		/// <summary>"settlement" or "worldmap": the prefix of this scanner's action keys and the
		/// name of its saved custom categories.</summary>
		public abstract string Id { get; }

		/// <summary>Whether this scanner's map is loaded.</summary>
		public abstract bool Loaded { get; }

		/// <summary>The game object that stands for the loaded map: another one means another map.</summary>
		protected abstract object MapIdentity { get; }

		/// <summary>The map's keys.</summary>
		protected abstract MapKeys Keys { get; }

		/// <summary>The built-in categories, in spoken order. Called with the game's data loaded.</summary>
		protected abstract void BuildTaxonomy(ScanTaxonomy taxonomy);

		/// <summary>The built-in backends.</summary>
		protected abstract IEnumerable<IScanBackend> CreateBackends();

		protected abstract IScanGeometry CreateGeometry(ScanDirectionWords words);

		/// <summary>Move the map's cursor, silently.</summary>
		protected abstract void MoveCursor(ScanPos position);

		/// <summary>What the cursor reads at a place.</summary>
		protected abstract string Describe(ScanPos position);

		/// <summary>Open the details of the place an entry is at: the same details the map's own
		/// details key gives there.</summary>
		protected abstract void OpenPlaceDetails(ScanPos position);

		/// <summary>The beep's scale on this map: steps to the side for full pan, steps up per semitone.</summary>
		protected abstract void BeepScale(out double panSteps, out double stepsPerSemitone);

		public abstract ScanPos? Cursor { get; }

		// ---- additions from other threads ----

		/// <summary>Add a category after the built-in ones. Call at load (RegisterScreens).</summary>
		public void AddCategory(ScanCategoryDef category) {
			if (category == null) throw new ArgumentNullException(nameof(category));
			_extraCategories.Add(() => category);
			_nav = null;
		}

		/// <summary>Add a category whose definition needs the game's data: made on first use.</summary>
		public void AddCategory(Func<ScanCategoryDef> category) {
			if (category == null) throw new ArgumentNullException(nameof(category));
			_extraCategories.Add(category);
			_nav = null;
		}

		/// <summary>Add a source of entries. Call at load (RegisterScreens).</summary>
		public void AddBackend(IScanBackend backend) {
			if (backend == null) throw new ArgumentNullException(nameof(backend));
			_extraBackends.Add(backend);
			_nav = null;
		}

		// ---- the navigator ----

		private void Ensure() {
			object map = MapIdentity;
			if (_nav != null && ReferenceEquals(map, _navMap)) return;
			var taxonomy = new ScanTaxonomy();
			BuildTaxonomy(taxonomy);
			foreach (var extra in _extraCategories) {
				var category = extra();
				if (category != null && taxonomy.Find(category.Key) == null) taxonomy.Add(category);
			}
			var text = ScanText.Instance;
			var words = new ScanDirectionWords(text, () => MapSettings.LongDirections);
			var nav = new ScanNav(taxonomy, CreateGeometry(words), this, text);
			foreach (var backend in CreateBackends()) nav.AddBackend(backend);
			foreach (var backend in _extraBackends) nav.AddBackend(backend);
			_store = new ScanPrefsStore(ScannerSettings.CustomData(Id));
			_favorites = new ScanFavorites(taxonomy, _store,
				position => Loc.T("scanner.custom.default_name", new { number = position }));
			_nav = nav;
			_navMap = map;
		}

		/// <summary>The navigator for the loaded map.</summary>
		public ScanNav Nav {
			get { Ensure(); return _nav; }
		}

		/// <summary>The player's own categories for this map.</summary>
		public ScanFavorites Favorites {
			get { Ensure(); return Fresh(); }
		}

		// The categories in memory are dropped when the saved ones changed under them (a reset of
		// the settings).
		private ScanFavorites Fresh() {
			if (_favorites != null && _store != null && _store.Stale) _favorites.Invalidate();
			return _favorites;
		}

		/// <summary>Lift the direction limit, if one is set.</summary>
		internal void ClearDirection() => _nav?.ClearDirection();

		/// <summary>Forget the navigator and every addition: the module is loading again.</summary>
		internal void Reset() {
			_nav = null;
			_favorites = null;
			_store = null;
			_navMap = null;
			_extraCategories.Clear();
			_extraBackends.Clear();
			_reported.Clear();
		}

		// ---- IScanHost ----

		public string JumpTo(ScanPos position) {
			MoveCursor(position);
			return Describe(position);
		}

		public void MoveTo(ScanPos position) => MoveCursor(position);

		public bool AutoMove => ScannerSettings.AutoMove;
		public bool CompassDirection => ScannerSettings.CompassDirection;
		public bool DirectionScope => ScannerSettings.DirectionScope;
		public bool Coordinates => ScannerSettings.Coordinates;

		public void Beep(ScanPos origin, ScanPos target) {
			if (!ScannerSettings.Beep || origin == target || _nav == null) return;
			var geometry = _nav.Geometry;
			geometry.Displacement(origin, target, out double right, out double up);
			BeepScale(out double panSteps, out double stepsPerSemitone);
			ScanBeepMath.Compute(right, up, geometry.Distance(origin, target), panSteps, stepsPerSemitone, 12,
				ScannerSettings.BeepRange, out float pan, out float pitch, out float volume);
			ScanBeep.Play(pan, pitch, volume);
		}

		public IReadOnlyList<ScanCustomDef> CustomCategories() => Fresh()?.Defs() ?? new List<ScanCustomDef>();

		// A backend that throws on every key press is logged once.
		public void Error(string message) {
			string first = message.Length > 120 ? message.Substring(0, 120) : message;
			if (_reported.Contains(first)) return;
			_reported.Add(first);
			Main.Log?.Error("[scanner] " + Id + ": " + message);
		}

		// ---- keys ----

		// Run one navigator call and speak its answer. Every scanner line answers a key press, so
		// it interrupts.
		private void Run(Func<ScanNav, string> action) {
			if (!Loaded) return;
			string line;
			try {
				line = action(Nav);
			} catch (Exception e) {
				Main.Log?.Error("[scanner] " + Id + ": " + e);
				return;
			}
			if (!string.IsNullOrEmpty(line)) Tts.Speak(line, interrupt: true);
		}

		/// <summary>Jump the cursor to a place the player can return from with the scanner's
		/// Backspace. For other tools that jump (bookmarks, an event's place).</summary>
		public void JumpCursor(ScanPos position) => Run(nav => nav.JumpCursorTo(position));

		private void Search() {
			if (!Loaded) return;
			ScanPromptScreen.Open(Loc.T("scanner.search.prompt"), "", query => Run(nav => nav.ApplySearch(query)));
		}

		/// <summary>Details of the entry the scanner is on, without moving the cursor.</summary>
		private void Details() {
			if (!Loaded) return;
			var entry = Nav.CurrentEntry;
			if (entry == null) {
				Tts.Speak(Loc.T("scanner.empty"), interrupt: true);
				return;
			}
			try {
				// The thing may be gone since it was spoken (a search result is not rebuilt).
				if (entry.Backend != null && !entry.Backend.Validate(entry, Cursor)) {
					Tts.Speak(Loc.T("scanner.gone"), interrupt: true);
					return;
				}
				// A backend whose things are not what stands on a tile gives its own details.
				if (entry.Backend is IScanDetails own && own.OpenDetails(entry)) return;
				OpenPlaceDetails(entry.Position);
			} catch (Exception e) {
				Main.Log?.Error("[scanner] " + Id + " details: " + e);
			}
		}

		/// <summary>Open the editor of the player's own categories for this map.</summary>
		public void EditCustomCategories() {
			var current = Screens.ScreenManager.Current;
			if (current == null) return;
			current.PushChild(new ScanCustomListScreen(this));
		}

		/// <summary>The name of this scanner's map, for the editor's title.</summary>
		public abstract string MapName { get; }

		private Input.InputAction Bind(string name, string labelKey, Action handler) => Keys.Register(Id + ".scanner." + name, labelKey, handler);

		internal void RegisterInput() {
			// The four levels, outermost first: Ctrl category, Shift subcategory, plain item, Alt instance.
			Bind("category.next", "scanner.bind.category.next", () => Run(n => n.CycleCategory(1))).AddBinding(Key.PageDown, ctrl: true).Repeating();
			Bind("category.prev", "scanner.bind.category.prev", () => Run(n => n.CycleCategory(-1))).AddBinding(Key.PageUp, ctrl: true).Repeating();
			Bind("subcategory.next", "scanner.bind.subcategory.next", () => Run(n => n.CycleSubcategory(1))).AddBinding(Key.PageDown, shift: true).Repeating();
			Bind("subcategory.prev", "scanner.bind.subcategory.prev", () => Run(n => n.CycleSubcategory(-1))).AddBinding(Key.PageUp, shift: true).Repeating();
			Bind("item.next", "scanner.bind.item.next", () => Run(n => n.CycleItem(1))).AddBinding(Key.PageDown).Repeating();
			Bind("item.prev", "scanner.bind.item.prev", () => Run(n => n.CycleItem(-1))).AddBinding(Key.PageUp).Repeating();
			Bind("instance.next", "scanner.bind.instance.next", () => Run(n => n.CycleInstance(1))).AddBinding(Key.PageDown, alt: true).Repeating();
			Bind("instance.prev", "scanner.bind.instance.prev", () => Run(n => n.CycleInstance(-1))).AddBinding(Key.PageUp, alt: true).Repeating();

			// One key each for the first three of the player's own categories; Shift goes back.
			// J, U and Y, where the Civ V mod has J, K and L: K and L are taken on these maps.
			Bind("custom1.next", "scanner.bind.custom1.next", () => Run(n => n.CycleCustomFlat(0, 1))).AddBinding(Key.J).Repeating();
			Bind("custom1.prev", "scanner.bind.custom1.prev", () => Run(n => n.CycleCustomFlat(0, -1))).AddBinding(Key.J, shift: true).Repeating();
			Bind("custom2.next", "scanner.bind.custom2.next", () => Run(n => n.CycleCustomFlat(1, 1))).AddBinding(Key.U).Repeating();
			Bind("custom2.prev", "scanner.bind.custom2.prev", () => Run(n => n.CycleCustomFlat(1, -1))).AddBinding(Key.U, shift: true).Repeating();
			Bind("custom3.next", "scanner.bind.custom3.next", () => Run(n => n.CycleCustomFlat(2, 1))).AddBinding(Key.Y).Repeating();
			Bind("custom3.prev", "scanner.bind.custom3.prev", () => Run(n => n.CycleCustomFlat(2, -1))).AddBinding(Key.Y, shift: true).Repeating();
			Bind("custom.edit", "scanner.bind.custom.edit", EditCustomCategories).AddBinding(Key.J, ctrl: true);

			// N is Home again, next to J (the Civ V mod's M is taken on both maps).
			Bind("jump", "scanner.bind.jump", () => Run(n => n.JumpToEntry())).AddBinding(Key.Home).AddBinding(Key.N);
			Bind("distance", "scanner.bind.distance", () => Run(n => n.DistanceFromCursor())).AddBinding(Key.End);
			Bind("return", "scanner.bind.return", () => Run(n => n.ReturnToPreJump())).AddBinding(Key.Backspace);
			Bind("search", "scanner.bind.search", Search).AddBinding(Key.F, ctrl: true);
			Bind("details", "scanner.bind.details", Details).AddBinding(Key.I, alt: true);

			// Limit the scanner to one direction (a setting; the keys say nothing while it is off).
			// Ctrl+Shift, where the Civ V mod has Ctrl: Ctrl+arrows skip tiles on the settlement.
			Bind("direction.north", "scanner.bind.direction.north", () => Run(n => n.SetDirection(ScanDirection.North))).AddBinding(Key.UpArrow, ctrl: true, shift: true);
			Bind("direction.south", "scanner.bind.direction.south", () => Run(n => n.SetDirection(ScanDirection.South))).AddBinding(Key.DownArrow, ctrl: true, shift: true);
			Bind("direction.west", "scanner.bind.direction.west", () => Run(n => n.SetDirection(ScanDirection.West))).AddBinding(Key.LeftArrow, ctrl: true, shift: true);
			Bind("direction.east", "scanner.bind.direction.east", () => Run(n => n.SetDirection(ScanDirection.East))).AddBinding(Key.RightArrow, ctrl: true, shift: true);
		}
	}

	/// <summary>A backend whose things have details of their own (a villager, not the tile it
	/// stands on).</summary>
	public interface IScanDetails {
		/// <summary>Open the entry's details. False to fall back to the details of its place.</summary>
		bool OpenDetails(ScanEntry entry);
	}

	/// <summary>The two scanners.</summary>
	public static class Scanners {
		public static readonly MapScanner Settlement = new SettlementScanner();
		public static readonly MapScanner World = new WorldScanner();
	}

	/// <summary>The pure core's words, from the string tables.</summary>
	internal sealed class ScanText: IScanText {
		public static readonly ScanText Instance = new ScanText();
		public string Text(string textKey) => Loc.T(textKey);
		public string Text(string textKey, object args) => Loc.T(textKey, args);
	}
}
