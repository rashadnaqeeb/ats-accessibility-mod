using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite.View.UI.Wiki;

namespace ATSAccessibility.Screens.Guidance {
	/// <summary>
	/// The encyclopedia (the game's WikiPopup). Two Tab stops: the tree, with a group per category
	/// and its entries inside, and the article the game shows, as lines.
	///
	/// Typing a name finds an entry in any category, closed ones too, so the game's own search
	/// fields are not here. The game fills a category's list only when it shows that category;
	/// the screen has each list filled, one a frame, when the encyclopedia opens.
	///
	/// Moving onto an unlocked entry shows it in the game, so Tab finds its article. Enter on an
	/// entry moves to the article. Escape closes the encyclopedia from either stop. Space reads the
	/// article as a page over the tree. A locked entry reads what the game shows in its place
	/// ("Locked", the level that unlocks it), shows nothing, and Enter refuses. Opened on a
	/// particular article, the encyclopedia starts in it.
	///
	/// An article is not read from the game's preview views. An entry that is a thing (a building,
	/// a glade event, a species, an effect, a trader) opens that thing's details page, the same
	/// page it has everywhere else; a guide topic is its header and text.
	/// </summary>
	public sealed class WikiScreen: PopupScreen<WikiPopup> {
		private readonly Queue<WikiCategoryPanel> _toFill = new Queue<WikiCategoryPanel>();
		private bool _started; // the tree has been built once since the encyclopedia opened
		private UnityEngine.Object _shown; // what the article lines are of
		private DetailsLines _article;
		// The entries of the last build, by their ids: which one the focus is on.
		private readonly Dictionary<ControlId, KeyValuePair<WikiCategoryButton, WikiSlot>> _entries =
			new Dictionary<ControlId, KeyValuePair<WikiCategoryButton, WikiSlot>>();

		public WikiScreen() : base(titleKey: "guidance.wiki.title", close: p => p.closeButton) { }

		public override void OnPush() {
			base.OnPush();
			_started = false;
			_toFill.Clear();
			if (View == null) return;
			foreach (var panel in View.panels)
				if (!ReferenceEquals(panel, View.current)) _toFill.Enqueue(panel); // the game has filled that one
		}

		public override void OnUpdate() {
			if (_toFill.Count > 0) Fill(_toFill.Dequeue());
			ShowFocused();
		}

		// The game shows the unlocked entry the focus is on, as a click on it would.
		private void ShowFocused() {
			var popup = View;
			var id = (Navigation.Active as GraphNavigator)?.FocusedNodeId;
			if (popup == null || id == null || !_entries.TryGetValue(id, out var entry)) return;
			WikiCategoryButton category = entry.Key;
			WikiSlot slot = entry.Value;
			if (slot == null || !slot.IsUnlocked()) return;
			Slots(category.Panel, out _, out var shown);
			if (ReferenceEquals(popup.current, category.Panel) && ReferenceEquals(shown, slot)) return;
			Show(popup, category, slot);
		}

		// Show an entry without the clicks' sounds: the category's own click turns the game to its
		// list, and the slot's pick is what its button does.
		private static void Show(WikiPopup popup, WikiCategoryButton category, WikiSlot slot) {
			if (!ReferenceEquals(popup.current, category.Panel)) category.OnClick();
			slot.Pick();
		}

		// In the article, a line that names nothing with a look is about the article's own thing.
		public override IEnumerable<object> LookThings {
			get {
				if (InArticle) yield return _shown;
			}
		}

		private static bool InArticle => Equals((Navigation.Active as GraphNavigator)?.FocusedStop, "article");

		public override object InitialFocusStop => View != null && OnArticle(View) ? "article" : "tree";

		// Whether the encyclopedia was opened on an article, and not just at its first page.
		private static bool OnArticle(WikiPopup popup) {
			Slots(popup.current, out var slots, out var current);
			return current != null && !(popup.current is WikiBasicPanel && ReferenceEquals(current, First(slots)));
		}

		protected override void Build(GraphBuilder b, WikiPopup popup) {
			Slots(popup.current, out _, out var shown);
			_entries.Clear();
			b.BeginStop("tree");
			foreach (var category in popup.categoryButtons) {
				if (!GraphBuilderControls.Shown(category)) continue;
				var button = category;
				var id = ControlNodes.Id(category.button);
				Slots(category.Panel, out var slots, out _);
				if (!_started && ReferenceEquals(category.Panel, popup.current) && OnArticle(popup)) b.Open(id);
				b.BeginGroup(id, GraphNodes.Group(() => button.text.text, searchInside: true));
				if (b.IsExpanded(id))
					foreach (var slot in slots) {
						if (Thing(slot) == null || !slot.gameObject.activeSelf) continue;
						var entryId = EntryId(slot);
						_entries[entryId] = new KeyValuePair<WikiCategoryButton, WikiSlot>(button, slot);
						b.AddItem(entryId, Entry(popup, button, slot));
					}
				b.EndGroup();
			}
			_started = true;

			b.BeginStop("article");
			var thing = shown != null ? Thing(shown) : null;
			if (thing != null) {
				if (!ReferenceEquals(thing, _shown) || _article == null) {
					_shown = thing;
					_article = new DetailsLines(Article(shown));
				}
				// With the thing's name, so that another article starts at its top.
				_article.Build(b, "wiki:article:" + thing.name + ":");
			}
		}

		// An entry: the slot's own text, which is the name or what the game shows for a locked one.
		// Its category may not be the one the game shows, so the slot's button is not asked whether
		// it can be pressed.
		private static NodeVtable Entry(WikiPopup popup, WikiCategoryButton category, WikiSlot slot) {
			bool unlocked = slot.IsUnlocked();
			var node = GraphNodes.Button(() => slot.textMesh.text, () => {
				if (!slot.IsUnlocked()) {
					ControlNodes.Refuse();
					return;
				}
				Slots(category.Panel, out _, out var picked);
				if (!ReferenceEquals(popup.current, category.Panel) || !ReferenceEquals(picked, slot)) Show(popup, category, slot);
				Tts.Stop(); // the article's first line answers the key
				Navigation.FocusStop("article");
			}, () => slot.IsUnlocked(), pressWhenDisabled: true);
			node.ExcludeFromSearch = !unlocked;
			// Enter on a locked entry: what the game writes in its place ("Unlocked at level 3").
			node.WithRefusal(() => slot.IsUnlocked() ? null : slot.GetLockedText());
			// A locked entry has no article; the game explains some locks in a tooltip on the slot.
			if (!unlocked) return node.WithText(() => slot.textMesh.text, () => slot.tooltiTrigger.enabled ? slot.GetTooltipDesc() : null);
			node.OnDetails = () => Details.OpenPage(Article(slot));
			node.Look = () => Thing(slot);
			return node;
		}

		// What writes an entry's article.
		private static Action<DetailsDoc> Article(WikiSlot slot) {
			if (slot is WikiBasicSlot basic) {
				// A guide topic is its header and its text. Some topics compose their text from the
				// game's state (the key bindings), so it is read again on every render of the page.
				var topic = basic.Topic;
				return doc => doc.Heading(topic.label.Text).Text(topic.Text);
			}
			return Details.Source(Thing(slot));
		}

		// An entry is known by the thing it shows, not by its slot: the game fills the same slot
		// objects again, and focus must stay with the entry.
		private static ControlId EntryId(WikiSlot slot) {
			var thing = Thing(slot);
			return ControlId.Referenced(thing, "wiki:entry:" + thing.GetType().Name + ":" + thing.name);
		}

		// The game's object behind an entry: what its details page is opened for. Null for a slot
		// the game has not filled.
		private static UnityEngine.Object Thing(WikiSlot slot) {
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

		private static WikiSlot First(IEnumerable<WikiSlot> slots) {
			foreach (var slot in slots) return slot;
			return null;
		}

		// The game gives each panel class its own slot list, picked slot and search bar, with no
		// common base to read them from.
		private static void Slots(WikiCategoryPanel panel, out IEnumerable<WikiSlot> slots, out WikiSlot current) {
			switch (panel) {
				case WikiBasicPanel p: slots = p.slots; current = p.current; break;
				case WikiBuildingsPanel p: slots = p.slots; current = p.currentSlot; break;
				case WikiEffectsPanel p: slots = p.slots; current = p.current; break;
				case WikiRacesPanel p: slots = p.slots; current = p.current; break;
				case WikiRelicsPanel p: slots = p.slots; current = p.current; break;
				case WikiTradersPanel p: slots = p.slots; current = p.current; break;
				default: slots = new WikiSlot[0]; current = null; break;
			}
		}

		// Fill a category's list as showing it would, without turning the game to it. There is no
		// control to press that does only this.
		private static void Fill(WikiCategoryPanel panel) {
			switch (panel) {
				case WikiBasicPanel p: p.SetUpSlots(p.searchBar.GetQuery()); break;
				case WikiBuildingsPanel p: p.SetUpSlots(p.searchBar.GetQuery()); break;
				case WikiEffectsPanel p: p.SetUpSlots(p.searchBar.GetQuery()); break;
				case WikiRacesPanel p: p.SetUpSlots(p.searchBar.GetQuery()); break;
				case WikiRelicsPanel p: p.SetUpSlots(p.searchBar.GetQuery()); break;
				case WikiTradersPanel p: p.SetUpSlots(p.searchBar.GetQuery()); break;
			}
		}
	}
}
