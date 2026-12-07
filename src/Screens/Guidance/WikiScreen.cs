using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite.View.UI.Wiki;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ATSAccessibility.Screens.Guidance {
	/// <summary>
	/// The encyclopedia (the game's WikiPopup). Three Tab stops:
	///
	/// - the tree: the game's categories, each a group. The game shows one category at a time, so
	///   one group is open at a time: Right or Enter on a category presses its button and its
	///   entries appear under it; Left folds it. Typing a name jumps to an entry. Enter on an
	///   entry presses it (the game shows its article) and opens the article as a page of lines;
	///   Space reads the same page without the press. A locked entry reads what the game shows in
	///   its place ("Locked", the level that unlocks it) and refuses;
	/// - the search of the open category: the game's own search field, its filter where it has
	///   one (building category, rarity, danger) and its clear button. The search filters the
	///   entries in the tree;
	/// - Close.
	///
	/// An article is not read from the game's preview views. An entry that is a thing (a building,
	/// a glade event, a species, an effect, a trader) opens that thing's details page, the same
	/// page it has everywhere else; a guide topic opens its header and text.
	/// </summary>
	public sealed class WikiScreen: PopupScreen<WikiPopup> {
		// Whether the player folded the open category. The mod's own view state: the game always
		// has one category open and has nothing to press to close it.
		private bool _folded;

		public WikiScreen() : base(titleKey: "guidance.wiki.title", close: p => p.closeButton) { }

		public override void OnPush() {
			base.OnPush();
			_folded = false;
		}

		protected override void Build(GraphBuilder b, WikiPopup popup) {
			var open = popup.current;
			var shelf = Shelf.Of(open);

			b.BeginStop("tree");
			foreach (var category in popup.categoryButtons) {
				if (!GraphBuilderControls.Shown(category)) continue;
				bool isOpen = open != null && ReferenceEquals(category.Panel, open);
				var id = ControlNodes.Id(category.button);
				b.BeginGroup(id, Category(category, isOpen), expanded: isOpen && !_folded);
				if (isOpen && !_folded) {
					bool any = false;
					foreach (var slot in shelf.Slots) {
						if (!Listed(slot)) continue;
						any = true;
						var entry = EntryId(slot);
						b.AddItem(entry, Entry(slot));
						if (ReferenceEquals(slot, shelf.Current)) b.SetStart(entry);
					}
					// A search can leave a category with nothing: say so, where the entries would be.
					if (!any) b.Line("wiki:empty", () => Loc.T("guidance.wiki.empty"));
				}
				b.EndGroup();
			}

			if (open != null && shelf.Field != null) {
				b.BeginStop("search");
				string name = Name(popup, open);
				b.TextField(shelf.Field, () => Loc.T("guidance.wiki.search", new { category = name }))
					.WithValue(() => Loc.T("guidance.wiki.count", new { count = Count(shelf.Slots) }));
				if (shelf.Filter != null) b.Dropdown(shelf.Filter, () => Loc.T("guidance.wiki.filter"));
				b.Button(shelf.Clear, () => Loc.T("guidance.wiki.clear"))
					.WithResult(shelf.Clear, () => Loc.T("guidance.wiki.count", new { count = Count(shelf.Slots) }));
			}

			b.BeginStop("buttons");
			b.Close(popup.closeButton);
		}

		// A category: its button's text. Opening it presses the button, as a click would.
		private NodeVtable Category(WikiCategoryButton category, bool isOpen) {
			var node = GraphNodes.Group(() => category.text.text);
			node.OnExpand = () => {
				_folded = false;
				if (!isOpen && !Press.Left(category.button)) ControlNodes.Refuse();
			};
			// Only the open category folds. The engine also collapses a group it has just opened
			// and found empty (a category whose button refused the press): that is not the player
			// folding anything.
			node.OnCollapse = () => {
				if (isOpen) _folded = true;
			};
			return node;
		}

		// An entry: the slot's own text, which is the name or what the game shows for a locked one.
		private static NodeVtable Entry(WikiSlot slot) {
			var node = ControlNodes.Button(slot.button, () => slot.textMesh.text);
			node.OnActivate = () => {
				if (!Press.Left(slot.button)) {
					ControlNodes.Refuse();
					return;
				}
				Article(slot);
			};
			// A locked entry has no article; the game explains some locks in a tooltip on the slot.
			node.OnDetails = () => {
				if (slot.IsUnlocked()) Article(slot);
				else Details.OpenControl(slot);
			};
			return node;
		}

		private static void Article(WikiSlot slot) {
			if (slot is WikiBasicSlot basic) {
				// A guide topic is its header and its text. Some topics compose their text from the
				// game's state (the key bindings), so it is read again on every render of the page.
				var topic = basic.Topic;
				Details.OpenPage(doc => doc.Heading(topic.label.Text).Text(topic.Text));
				return;
			}
			Details.Open(Thing(slot));
		}

		// An entry is known by the thing it shows, not by its slot: the game reuses the same slot
		// objects for whatever a search or a filter leaves, and focus must stay with the entry.
		private static ControlId EntryId(WikiSlot slot) {
			var thing = Thing(slot) as Object;
			return thing != null ? ControlId.Referenced(thing, "wiki:entry:" + thing.GetType().Name + ":" + thing.name) : ControlNodes.Id(slot.button);
		}

		// The game's object behind an entry: what its details page is opened for.
		private static object Thing(WikiSlot slot) {
			switch (slot) {
				case WikiBasicSlot topic: return topic.Topic;
				case WikiBuildingSlot building: return building.Building;
				case WikiEffectSlot effect: return effect.Effect;
				case WikiRaceSlot race: return race.Race;
				case WikiRelicSlot relic: return relic.Relic;
				case WikiTraderSlot trader: return trader.Trader;
				default: return null;
			}
		}

		private static string Name(WikiPopup popup, WikiCategoryPanel panel) {
			foreach (var category in popup.categoryButtons)
				if (ReferenceEquals(category.Panel, panel)) return category.text.text;
			return null;
		}

		// Whether the open category lists this slot. The game switches the slots it does not need
		// off, and the panel they sit in is up, so nothing above the slot is looked at: a category
		// can have hundreds of slots, and their count is read every frame on the search field.
		private static bool Listed(WikiSlot slot) => slot.gameObject.activeSelf;

		private static int Count(IEnumerable<WikiSlot> slots) {
			int count = 0;
			foreach (var slot in slots)
				if (Listed(slot)) count++;
			return count;
		}

		/// <summary>What every category panel has, under one shape: the game gives each panel
		/// class its own slot list, picked slot and search bar, with no common base to read them
		/// from.</summary>
		private readonly struct Shelf {
			private static readonly WikiSlot[] None = new WikiSlot[0];

			public readonly IEnumerable<WikiSlot> Slots;
			public readonly WikiSlot Current;
			public readonly TMP_InputField Field;
			public readonly Button Clear;
			public readonly TMP_Dropdown Filter;

			private Shelf(IEnumerable<WikiSlot> slots, WikiSlot current, TMP_InputField field, Button clear, TMP_Dropdown filter) {
				Slots = slots ?? None;
				Current = current;
				Field = field;
				Clear = clear;
				Filter = filter;
			}

			public static Shelf Of(WikiCategoryPanel panel) {
				switch (panel) {
					case WikiBasicPanel p:
						return new Shelf(p.slots, p.current, p.searchBar.inputField, p.searchBar.clearButton, null);
					case WikiBuildingsPanel p:
						return new Shelf(p.slots, p.currentSlot, p.searchBar.inputField, p.searchBar.clearButton, p.searchBar.typeDropdown);
					case WikiEffectsPanel p:
						return new Shelf(p.slots, p.current, p.searchBar.inputField, p.searchBar.clearButton, p.searchBar.typeDropdown);
					case WikiRacesPanel p:
						return new Shelf(p.slots, p.current, p.searchBar.inputField, p.searchBar.clearButton, null);
					case WikiRelicsPanel p:
						return new Shelf(p.slots, p.current, p.searchBar.inputField, p.searchBar.clearButton, p.searchBar.typeDropdown);
					case WikiTradersPanel p:
						return new Shelf(p.slots, p.current, p.searchBar.inputField, p.searchBar.clearButton, null);
					default:
						return new Shelf(null, null, null, null, null);
				}
			}
		}
	}
}
