using System;
using System.Collections.Generic;

namespace ATSAccessibility.Map.Scanner {
	// The scanner's pure core: everything in this folder is free of Unity and game types, so the
	// test project compiles it by link and runs it with no game. Keep it that way.
	//
	// The model is the Civ V mod's scanner, ported: a hierarchy of category, subcategory, item and
	// instance, built fresh from the backends on every key press (a snapshot), sorted by distance
	// from the cursor.

	/// <summary>A place on a map, as the scanner sees it: two integers. On the settlement these are
	/// the tile's x and y. On the world map they are the hex's axial coordinates (the x and z of the
	/// game's cube coordinates).</summary>
	public readonly struct ScanPos: IEquatable<ScanPos> {
		public readonly int X;
		public readonly int Y;

		public ScanPos(int x, int y) { X = x; Y = y; }

		public bool Equals(ScanPos other) => X == other.X && Y == other.Y;
		public override bool Equals(object obj) => obj is ScanPos other && Equals(other);
		public override int GetHashCode() => unchecked(X * 73856093 ^ Y * 19349663);
		public static bool operator ==(ScanPos a, ScanPos b) => a.Equals(b);
		public static bool operator !=(ScanPos a, ScanPos b) => !a.Equals(b);
		public override string ToString() => "(" + X + ", " + Y + ")";

		/// <summary>A stable order for places at the same distance: by row, then by column.</summary>
		public static int Compare(ScanPos a, ScanPos b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X);
	}

	/// <summary>The four directions the scanner can be limited to.</summary>
	public enum ScanDirection { North, East, South, West }

	/// <summary>
	/// One findable thing, produced by a backend's <see cref="IScanBackend.Scan"/>. A backend makes
	/// fresh entries on every scan and keeps none.
	/// </summary>
	public sealed class ScanEntry {
		/// <summary>Where it is. <see cref="IScanBackend.Validate"/> may move it (a group of tiles
		/// whose nearest member changed).</summary>
		public ScanPos Position;

		/// <summary>The backend that made the entry: asked whether it is still there and for its name.</summary>
		public IScanBackend Backend;

		/// <summary>The backend's own handle on the thing (the game object, an id). The core never
		/// reads it.</summary>
		public object Data;

		/// <summary>The key of a category of the map's taxonomy.</summary>
		public string Category;

		/// <summary>The key of a named subcategory of that category, or <see cref="ScanTaxonomy.All"/>
		/// for a thing that belongs to none.</summary>
		public string Subcategory;

		/// <summary>The spoken name, already in the player's language. Entries with the same name
		/// are one item with several instances.</summary>
		public string ItemName;

		/// <summary>Optional. Groups by this instead of by <see cref="ItemName"/>: keeps things with
		/// the same name apart, or puts things with different names in one item.</summary>
		public string ItemKey;

		/// <summary>Optional. The thing's own name inside an item that groups differently named
		/// things. Spoken after the item name, and matched by search and keywords as well.</summary>
		public string InstanceName;

		/// <summary>Identifies the thing across scans, so the scanner stays on it when the list is
		/// rebuilt. Two entries for the same thing carry the same key; different things never do.</summary>
		public string Key;

		/// <summary>Optional second sort value, after distance.</summary>
		public double SortKey;
	}

	/// <summary>A source of findable things for one map.</summary>
	public interface IScanBackend {
		/// <summary>For the log.</summary>
		string Name { get; }

		/// <summary>Everything this backend can find right now, read live from the game.</summary>
		IEnumerable<ScanEntry> Scan();

		/// <summary>Whether the thing is still there. Called each time the scanner lands on it.
		/// <paramref name="cursor"/> is the cursor's place, for a backend that wants to move the
		/// entry to its member nearest the cursor.</summary>
		bool Validate(ScanEntry entry, ScanPos? cursor);

		/// <summary>The thing's name as spoken now (read live; <see cref="ScanEntry.ItemName"/> is
		/// only what it was grouped by).</summary>
		string FormatName(ScanEntry entry);
	}

	/// <summary>A spoken label: a string-table key, a fixed text, or a text read live from the game.</summary>
	public sealed class ScanLabel {
		private readonly string _textKey;
		private readonly string _text;
		private readonly Func<string> _source;

		private ScanLabel(string textKey, string text, Func<string> source) {
			_textKey = textKey;
			_text = text;
			_source = source;
		}

		/// <summary>A label from the mod's string tables.</summary>
		public static ScanLabel Key(string labelKey) => new ScanLabel(labelKey, null, null);

		/// <summary>A label that is already text (a name the player typed).</summary>
		public static ScanLabel Text(string text) => new ScanLabel(null, text, null);

		/// <summary>A label the game supplies, read at the moment of speaking.</summary>
		public static ScanLabel Live(Func<string> source) => new ScanLabel(null, null, source);

		public string Resolve(IScanText text) {
			if (_text != null) return _text;
			if (_source != null) return _source() ?? "";
			return text.Text(_textKey);
		}
	}

	/// <summary>A named subcategory of a category.</summary>
	public sealed class ScanSubcategoryDef {
		public string Key { get; }
		public ScanLabel Label { get; }

		public ScanSubcategoryDef(string key, ScanLabel label) {
			Key = key;
			Label = label;
		}
	}

	/// <summary>A category of a map's taxonomy.</summary>
	public sealed class ScanCategoryDef {
		public string Key { get; }
		public ScanLabel Label { get; }

		/// <summary>The named subcategories, in spoken order. "All" is implied and comes first.</summary>
		public List<ScanSubcategoryDef> Subcategories { get; } = new List<ScanSubcategoryDef>();

		/// <summary>Items are ranked by <see cref="ScanEntry.SortKey"/>, highest first, instead of
		/// nearest first, and the backend fills "all" itself.</summary>
		public bool Resort { get; set; }

		/// <summary>Every landing in this category moves the cursor, whatever the setting says.</summary>
		public bool AutoMove { get; set; }

		public ScanCategoryDef(string key, ScanLabel label) {
			Key = key;
			Label = label;
		}

		public ScanCategoryDef Sub(string key, ScanLabel label) {
			Subcategories.Add(new ScanSubcategoryDef(key, label));
			return this;
		}
	}

	/// <summary>The categories of one map, in spoken order.</summary>
	public sealed class ScanTaxonomy {
		/// <summary>The key of the implied first subcategory of every category.</summary>
		public const string All = "all";

		public List<ScanCategoryDef> Categories { get; } = new List<ScanCategoryDef>();

		public ScanCategoryDef Add(ScanCategoryDef category) {
			Categories.Add(category);
			return category;
		}

		public ScanCategoryDef Find(string key) {
			foreach (var category in Categories)
				if (category.Key == key) return category;
			return null;
		}
	}

	/// <summary>The mod's own words, for the pure core: the module answers from the string tables,
	/// a test from a table of its own.</summary>
	public interface IScanText {
		string Text(string textKey);
		string Text(string textKey, object args);
	}

	/// <summary>
	/// Distance and direction on one kind of map. The settlement's square grid has its own
	/// (<see cref="SquareGeometry"/>); the world map's wraps the map core's hex geometry.
	/// </summary>
	public interface IScanGeometry {
		/// <summary>Cursor steps between two places. The sort order and the spoken count.</summary>
		int Distance(ScanPos from, ScanPos to);

		/// <summary>The way from one place to another as steps along the grid's own axes
		/// ("3e, 5n"). Empty for the same place.</summary>
		string DirectionString(ScanPos from, ScanPos to);

		/// <summary>The same as one distance and the nearest of eight compass points ("6ne").</summary>
		string CompassString(ScanPos from, ScanPos to);

		/// <summary>Whether <paramref name="to"/> lies in the quarter circle that opens from
		/// <paramref name="from"/> towards <paramref name="direction"/>. The same place always does.</summary>
		bool InArc(ScanPos from, ScanPos to, ScanDirection direction);

		/// <summary>How far right and how far up <paramref name="to"/> is on screen, in grid steps:
		/// the beep's pan and pitch.</summary>
		void Displacement(ScanPos from, ScanPos to, out double right, out double up);

		/// <summary>The spoken coordinates of a place. Empty when the map has none to give.</summary>
		string CoordinateString(ScanPos position);

		/// <summary>The spoken name of a direction ("north", or "n").</summary>
		string DirectionName(ScanDirection direction);
	}

	/// <summary>What the navigator needs from the map it runs on.</summary>
	public interface IScanHost {
		/// <summary>The cursor's place, or null with no map.</summary>
		ScanPos? Cursor { get; }

		/// <summary>Move the cursor there (the camera follows) and answer what the cursor reads
		/// there, for the caller to speak.</summary>
		string JumpTo(ScanPos position);

		/// <summary>Move the cursor there and say nothing.</summary>
		void MoveTo(ScanPos position);

		/// <summary>Setting: every landing moves the cursor.</summary>
		bool AutoMove { get; }

		/// <summary>Setting: one distance and a compass point instead of steps along the axes.</summary>
		bool CompassDirection { get; }

		/// <summary>Setting: the direction keys may limit the scanner to one direction.</summary>
		bool DirectionScope { get; }

		/// <summary>Setting: each entry is followed by its coordinates.</summary>
		bool Coordinates { get; }

		/// <summary>Play the direction beep from one place towards another (the host checks its own
		/// setting).</summary>
		void Beep(ScanPos origin, ScanPos target);

		/// <summary>The player's own categories, in spoken order.</summary>
		IReadOnlyList<ScanCustomDef> CustomCategories();

		/// <summary>A backend threw. The scan goes on without it.</summary>
		void Error(string message);
	}

	/// <summary>One of the player's own categories, as the snapshot builder takes it.</summary>
	public sealed class ScanCustomDef {
		/// <summary>"custom:" and the category's id.</summary>
		public string Key;

		/// <summary>The name the player gave it.</summary>
		public string Name;

		/// <summary>The parts of the taxonomy it collects, each a subcategory of the custom category.</summary>
		public List<ScanSelector> Selectors = new List<ScanSelector>();

		/// <summary>Words to match names against, each a subcategory of its own.</summary>
		public List<string> Keywords = new List<string>();
	}

	/// <summary>A whole category (<see cref="Subcategory"/> is "all") or one of its subcategories.</summary>
	public sealed class ScanSelector {
		public string Category;
		public string Subcategory;
		public ScanLabel Label;
	}
}
