using System;
using System.Collections.Generic;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite.Buildings.UI;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.Buildings {
	/// <summary>
	/// The seam for building panels. One screen (<see cref="BuildingScreen"/>) covers every
	/// subclass of the game's <c>BuildingPanel</c>; what it contains is a list of sections, each
	/// one Tab stop. A panel class says which sections it has by registering a layout:
	///
	/// <code>
	/// BuildingSections.For&lt;HydrantPanel&gt;((sections, panel) =>
	///     sections.Add("fuel", BuildingSections.Order.Storage, "buildings.section.fuel",
	///         b => ProductionSections.BlightFuel(b, panel.fuelPanel)));
	/// </code>
	///
	/// Layouts run from the base class down on every render: the layout for <c>BuildingPanel</c>
	/// first (status, construction, workers, upgrades, effects), then
	/// <c>ProductionBuildingPanel</c>'s (tabs, statistics), then the panel's own. So a layout only
	/// adds what its class adds, and may <see cref="SectionList.Remove"/> what a base class
	/// declared, or replace it by adding the same key.
	///
	/// A layout keeps nothing: it gets the live panel and declares closures that read it. A section
	/// that declares no node this render is absent from the Tab order, so a layout lists every part
	/// its panel has and lets the one-line control methods skip what the game is not showing.
	/// </summary>
	public static class BuildingSections {
		/// <summary>Where the shared sections sit. A section of your own goes between them.</summary>
		public static class Order {
			public const int Status = 100;
			public const int Construction = 200;
			public const int Workers = 300;
			public const int Tabs = 400;
			public const int Recipes = 500;
			public const int Ingredients = 600;
			public const int Storage = 700;
			public const int Rainpunk = 800;
			public const int Upgrades = 900;
			public const int Effects = 1000;
			public const int Statistics = 1100;
		}

		/// <summary>The keys of the shared sections, for <see cref="SectionList.Add"/> and
		/// <see cref="SectionList.Remove"/>.</summary>
		public const string Status = "status";
		public const string Construction = "construction";
		public const string Workers = "workers";
		public const string Tabs = "tabs";
		public const string Recipes = "recipes";
		public const string Ingredients = "ingredients";
		public const string Storage = "storage";
		public const string Rainpunk = "rainpunk";
		public const string Upgrades = "upgrades";
		public const string Effects = "effects";
		public const string Statistics = "statistics";

		/// <summary>The Tab stop of a section, for <c>Navigation.FocusStop</c>.</summary>
		public static string StopKey(string section) => "buildings:" + section;

		private sealed class Layout {
			public Type Panel;
			public Action<SectionList, BuildingPanel> Run;
		}

		private static readonly List<Layout> _layouts = new List<Layout>();

		// A section whose build threw, by panel class and section key, and until when it sits out.
		private static readonly Dictionary<string, float> _broken = new Dictionary<string, float>();
		private const float RetryAfter = 2f;

		/// <summary>Register a layout for panel class <typeparamref name="TPanel"/>. Call it from
		/// your area's <c>RegisterScreens</c>. It also runs for every subclass of the class. A class
		/// may have several layouts (another area adding a section to a panel that is not its
		/// own); they run in the order they were registered.</summary>
		public static void For<TPanel>(Action<SectionList, TPanel> layout) where TPanel : BuildingPanel {
			if (layout == null) throw new ArgumentNullException(nameof(layout));
			_layouts.Add(new Layout { Panel = typeof(TPanel), Run = (sections, panel) => layout(sections, (TPanel)panel) });
		}

		/// <summary>Forget every layout, on module unload: a second load registers them again.</summary>
		internal static void Reset() {
			_layouts.Clear();
			_broken.Clear();
		}

		/// <summary>Declare the sections of a live panel into the builder.</summary>
		internal static void Build(GraphBuilder b, BuildingPanel panel) {
			var sections = new SectionList();
			// Base classes first: the panel's class chain from the top down, and for each class its
			// layouts in the order they were registered.
			var chain = new List<Type>();
			for (var type = panel.GetType(); type != null && typeof(BuildingPanel).IsAssignableFrom(type); type = type.BaseType)
				chain.Add(type);
			for (int i = chain.Count - 1; i >= 0; i--)
				for (int at = 0; at < _layouts.Count; at++) {
					var layout = _layouts[at];
					if (layout.Panel != chain[i]) continue;
					// A layout that throws would blank the panel on every render. It loses this
					// one render, then sits out for a moment so the rest of the panel reads.
					string id = "layout:" + layout.Panel.Name + ":" + at;
					if (SittingOut(id)) continue;
					try {
						layout.Run(sections, panel);
					} catch (Exception e) {
						SitOut(id);
						throw new InvalidOperationException("building layout for " + layout.Panel.Name + " threw; it sits out for a moment", e);
					}
				}
			sections.Emit(b, panel.GetType().Name);
		}

		internal static bool SittingOut(string id) => _broken.TryGetValue(id, out float until) && UnityEngine.Time.unscaledTime < until;

		internal static void SitOut(string id) => _broken[id] = UnityEngine.Time.unscaledTime + RetryAfter;
	}

	/// <summary>
	/// The sections of one building panel for one render, in order. See
	/// <see cref="BuildingSections"/>.
	/// </summary>
	public sealed class SectionList {
		private sealed class Section {
			public string Key;
			public int Order;
			public string NameKey;
			public Component Part;
			public Component HintPart;
			public Action<GraphBuilder> Build;
		}

		private readonly List<Section> _sections = new List<Section>();

		/// <summary>Add a section: one Tab stop. <paramref name="key"/> names the stop and must be
		/// stable. <paramref name="nameKey"/> is the string spoken when focus enters the section
		/// ("Workers"); null for none. <paramref name="build"/> declares the section's nodes from
		/// the live panel, and leaves every row, context and group it opens closed. Adding a key
		/// that exists replaces that section.
		///
		/// Pass as <paramref name="part"/> the game's sub-panel the section reads, when it has
		/// one: most carry a header text of the game's own ("Produced Goods", "Fuel Reserves"),
		/// already in the player's language, and that is then the spoken name instead of
		/// <paramref name="nameKey"/>. The game's explanation of the sub-panel is the section's hint
		/// (<see cref="SectionHints"/>); pass <paramref name="hintPart"/> when that is on another object.</summary>
		public SectionList Add(string key, int order, string nameKey, Action<GraphBuilder> build, Component part = null, Component hintPart = null) {
			if (string.IsNullOrEmpty(key)) throw new ArgumentException("a section needs a key", nameof(key));
			if (build == null) throw new ArgumentNullException(nameof(build));
			var section = Find(key);
			if (section == null) _sections.Add(section = new Section { Key = key });
			section.Order = order;
			section.NameKey = nameKey;
			section.Part = part;
			section.HintPart = hintPart ?? part;
			section.Build = build;
			return this;
		}

		/// <summary>Drop a section a base class declared. Unknown keys are ignored.</summary>
		public SectionList Remove(string key) {
			_sections.RemoveAll(s => s.Key == key);
			return this;
		}

		// The header text the game shows on one of its sub-panels. The prefabs keep it as a child
		// object named "Header" with no field pointing at it, so it is found by that name.
		private static string HeaderOf(Component part) {
			if (part == null) return null;
			foreach (Transform child in part.transform) {
				if (child.name != "Header" || !child.gameObject.activeInHierarchy) continue;
				var text = child.GetComponent<TMP_Text>();
				if (text != null && !string.IsNullOrWhiteSpace(text.text)) return text.text;
			}
			return null;
		}

		private Section Find(string key) {
			foreach (var s in _sections)
				if (s.Key == key) return s;
			return null;
		}

		// Declare every section as a Tab stop, in ascending order (equal orders keep the order
		// they were added in).
		//
		// A section whose build throws cannot be cut out of a half-built graph, so that one render
		// is lost (the navigator logs it). The section then sits out for a moment, so the rest of
		// the panel keeps working, and is tried again.
		internal void Emit(GraphBuilder b, string panelName) {
			var ordered = new List<Section>(_sections);
			ordered.Sort((x, y) => x.Order != y.Order ? x.Order.CompareTo(y.Order) : _sections.IndexOf(x).CompareTo(_sections.IndexOf(y)));
			foreach (var section in ordered) {
				string id = panelName + ":" + section.Key;
				if (BuildingSections.SittingOut(id)) continue;
				b.BeginStop(BuildingSections.StopKey(section.Key));
				string name = HeaderOf(section.Part) ?? (section.NameKey != null ? Loc.T(section.NameKey) : null);
				bool named = !string.IsNullOrWhiteSpace(name);
				var hint = SectionHints.Of(section.HintPart);
				// A section with a hint and no name is a level of its own all the same.
				if (hint != null) named = true;
				if (named) b.PushContext(name ?? "", null, positions: false, hint: hint);
				try {
					section.Build(b);
				} catch (Exception e) {
					BuildingSections.SitOut(id);
					throw new InvalidOperationException("building section '" + id + "' threw; it sits out for a moment", e);
				}
				if (named) b.PopContext();
			}
		}
	}
}
