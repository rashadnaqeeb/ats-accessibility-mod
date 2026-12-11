using System;
using System.Collections.Generic;
using ATSAccessibility.Screens.Buildings;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings;
using Eremite.Buildings.UI;
using Eremite.Model;
using Eremite.View.HUD;
using Eremite.View.Popups;
using Eremite.View.Popups.Recipes;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// The recipes window: every good that can be made (or, listed by ingredient, every good
	/// that is used), and which buildings do it. The stops: the
	/// goods, after the two switches of what is listed (by product or by ingredient, Show All), the goods
	/// related to the picked recipe, the window's buttons. The goods are in closed groups by category, the game's category
	/// buttons left out and the game kept on All. Focus starts in the goods, or on the good the
	/// window was opened for, its category open.
	///
	/// The game's search box is left out: typing finds a good. Where the game fills the box itself
	/// (the window opened for one good, a related good pressed), the box is emptied again and focus
	/// lands on that good, open, in the whole list (<see cref="Unfilter"/>).
	///
	/// A good is a tree group, and its expansion is the game's own: Right, Left or Enter press the
	/// slot's expand button, and the group is open while the slot is. Expanding picks the first
	/// recipe in the game, which fills the related goods; after that they show the recipe whose
	/// group focus is inside. Inside are the limits, then one group per recipe: a built workshop's is the recipe's switch (Enter turns it on or off) and holds
	/// the workshop's own limit and ingredients; one not built yet only shows the recipe and, with
	/// its blueprint, a Build button.
	///
	/// The game reuses its slots by position on every search and takes the recipe slots from a
	/// pool, so nothing here is identified by a slot: a good by its name, a recipe by the good,
	/// the building and the recipe's name.
	/// </summary>
	public sealed class RecipesScreen: PopupScreen<RecipesPopup> {
		private const string GoodsStop = "goods";

		public RecipesScreen() : base(titleKey: "economy.recipes.title", close: p => p.hideButton) { }

		// The good the window was opened for: focus starts on it.
		private string _opened;

		public override object InitialFocusStop => _opened == null ? GoodsStop : null;

		// What the game was asked to show and does not list, said after the window's name.
		private string _missing;

		// The recipes' groups of the last build, by their ids: the related goods follow the one
		// focus is inside. The game deals its rows out again whenever the list changes, so each
		// answers with its row only while that row still shows the recipe the group was built from.
		private static readonly Dictionary<ControlId, Func<IRecipeSlot>> _recipes = new Dictionary<ControlId, Func<IRecipeSlot>>();

		public override void OnUpdate() {
			base.OnUpdate();
			var popup = View;
			var navigator = Navigation.Active as GraphNavigator;
			if (popup == null || navigator == null) return;
			foreach (var id in navigator.FocusedGroups) {
				if (!_recipes.TryGetValue(id, out var row)) continue;
				var slot = row();
				if (slot == null) return; // dealt to another recipe since the build: the next build finds it
				// The row's own handler, not a press on its button: this follows the focus, and a
				// click would sound on every arrow key. A pooled slot that was the picked one before
				// it was reused is still the game's current one but no longer lit: the game ignores
				// it until the pick is cleared.
				if (!Picked(slot)) {
					popup.ClearPick();
					popup.OnSlotInteraction(slot);
				}
				return;
			}
		}

		private static bool Picked(IRecipeSlot slot) {
			switch (slot) {
				case RecipesPopupWorkshopSlot workshop: return workshop.highlight.isOn;
				case RecipesPopupWorkshopPreviewSlot preview: return preview.highlight.isOn;
				default: return true;
			}
		}

		public override void OnPush() {
			_opened = _missing = null;
			_started = false;
			// The goods are grouped by category here: the game is kept on its first category, All.
			var all = View.categoriesSlots.Count > 0 ? View.categoriesSlots[0] : null;
			if (all != null && View.currentCategorySlot != all) View.OnCategoryClicked(all);
			string asked = View.searchBar.inputField.text;
			if (string.IsNullOrEmpty(View.searchBar.query)) return;
			_opened = Unfilter(View);
			if (_opened != null) return;
			foreach (var good in MB.Settings.Goods)
				if (good.displayName.Text == asked) _missing = Spoken.Join(asked, Loc.T("economy.recipes.none"));
		}

		public override void OnFocus() {
			base.OnFocus();
			if (_missing != null) Tts.Speak(_missing);
			_missing = null;
		}

		// Empty the game's search box. The good it named is opened in the whole list, as the game
		// opens a single result. Returns that good, or null when the game did not list it.
		private static string Unfilter(RecipesPopup popup) {
			var bar = popup.searchBar;
			string asked = bar.inputField.text, found = null;
			foreach (var slot in popup.globalSlots)
				if (slot.gameObject.activeSelf && MB.Settings.GetGood(slot.good).displayName.Text == asked) found = slot.good;
			bar.SearchGood("", bar.GetSearchType());
			foreach (var slot in popup.globalSlots)
				if (slot.gameObject.activeSelf && slot.good == found && !slot.isExpanded) slot.Expand();
			return found;
		}

		protected override void Build(GraphBuilder b, RecipesPopup popup) {
			_recipes.Clear();
			Goods(b, popup);
			if (_opened != null) b.SetStart(GoodId(_opened));
			Related(b, popup);

			b.BeginStop("buttons");
			// Save and Load are pictures named by their tooltips. The game answers neither with more
			// than a sound.
			b.Button(popup.saveButton, () => Details.NameOfControl(popup.saveButton) ?? Loc.T("economy.recipes.save"))
				.WithResult(() => Loc.T("economy.recipes.saved"));
			b.Button(popup.loadButton, () => Details.NameOfControl(popup.loadButton) ?? Loc.T("economy.recipes.load"))
				.WithResult(() => Loc.T("economy.recipes.loaded"));
			// The button's own text names the game's key for it, which the mod's type-ahead takes.
			b.Button(popup.resetButton, () => Loc.T("economy.recipes.reset"))
				.WithResult(() => Changed(popup, Spoken.Join(popup.GetCurrentCategoryText(), popup.GetCurrentTypeText())));
		}

		// ---- what is listed ----

		private static int Count(RecipesPopup popup) {
			int count = 0;
			foreach (var slot in popup.globalSlots)
				if (slot.gameObject.activeSelf) count++;
			return count;
		}

		private static string Found(RecipesPopup popup) => Loc.T("economy.recipes.found", new { count = Count(popup) });

		// The answer to a key that changed the list: the control's new state and how many goods it left.
		private static string Changed(RecipesPopup popup, string state)
			=> string.IsNullOrEmpty(state) ? null : Loc.T("economy.recipes.changed", new { state, found = Found(popup) });

		private static void FiltersList(NodeVtable node, RecipesPopup popup) {
			var state = node.StateText;
			if (state != null) node.StateText = () => Changed(popup, state());
		}

		private static void Filter(GraphBuilder b, RecipesPopup popup) {
			var bar = popup.searchBar;
			Func<string> type = () => GameData.Text(bar.GetSearchType() == SearchType.Ingredient
				? "GameUI_RecipesPopup_SearchType_Ingredient" : "GameUI_RecipesPopup_SearchType_Result");
			b.Button(bar.typeToggle.button, () => Loc.T("economy.recipes.list_by")).WithValue(type, live: false)
				.WithControlDetails(bar.GetSearchType() == SearchType.Ingredient ? bar.typeToggle.ingredientsIcon : bar.typeToggle.productsIcon)
				.WithResult(() => Changed(popup, type()));
			FiltersList(b.Toggle(bar.allToggle), popup);
		}

		// ---- the goods ----

		private static ControlId GoodId(string good) => ControlId.Structural("economy:recipes:good:" + good);

		// The window has been built once since it opened: the good it was opened for has had its
		// category opened.
		private bool _started;

		// The goods under a closed group per category, in the game's order of categories; the game's
		// own category buttons are left out. The heading is what the list is by ("Product").
		private void Goods(GraphBuilder b, RecipesPopup popup) {
			b.BeginStop(GoodsStop).PushContext(popup.GetCurrentTypeText(), Loc.T("common.role.list"));
			// First the two switches of what is listed: by product or ingredient, and Show All.
			Filter(b, popup);
			var groups = new List<KeyValuePair<GoodCategoryModel, List<GlobalRecipeSlot>>>();
			foreach (var slot in popup.globalSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var category = MB.Settings.GetGood(slot.good).category;
				int at = groups.FindIndex(g => g.Key == category);
				if (at < 0) {
					groups.Add(new KeyValuePair<GoodCategoryModel, List<GlobalRecipeSlot>>(category, new List<GlobalRecipeSlot>()));
					at = groups.Count - 1;
				}
				groups[at].Value.Add(slot);
			}
			var order = new List<GoodCategoryModel>(MB.Settings.GoodsCategories);
			groups.Sort((x, y) => order.IndexOf(x.Key).CompareTo(order.IndexOf(y.Key)));
			foreach (var group in groups) {
				var category = group.Key;
				var id = ControlId.Structural("economy:recipes:category:" + (category != null ? category.Name : "none"));
				if (!_started && _opened != null && group.Value.Exists(slot => slot.good == _opened)) b.Open(id);
				b.BeginGroup(id, GraphNodes.Group(() => category != null ? category.displayName.Text : Loc.T("economy.recipes.other"), searchInside: true)
					.WithValue(() => group.Value.Count.ToString(), live: false));
				if (b.IsExpanded(id))
					foreach (var slot in group.Value) Good(b, popup, slot);
				b.EndGroup();
			}
			if (groups.Count == 0) b.Line("economy:recipes:none", () => Loc.T("economy.recipes.none"));
			_started = true;
			b.PopContext();
		}

		private static void Good(GraphBuilder b, RecipesPopup popup, GlobalRecipeSlot slot) {
			string good = slot.good;
			var model = MB.Settings.GetGood(good);
			var head = GraphNodes.Group(() => model.displayName.Text)
				// None is live: the line would speak with every good made while the game runs.
				.WithValue(() => Loc.T("economy.stored", new { amount = GameMB.StorageService.Main.GetAmount(good) }), live: false)
				.WithValue(() => GraphBuilderControls.Shown(slot.limitPanel) && slot.limitPanel.current > 0
					? Loc.T("economy.recipes.limited", new { amount = slot.limitPanel.current }) : null, live: false)
				.WithValue(() => GameMB.StoragePrefsService.IsLimitActive(good)
					? Loc.T("economy.recipes.reserved", new { amount = GameMB.StoragePrefsService.GetLimit(good) }) : null, live: false)
				.With(GraphNodes.TooltipPart(() => Grades(slot)))
				.WithDetails(Details.Of(model));
			head.OnExpand = () => SetExpanded(slot, true);
			head.OnCollapse = () => SetExpanded(slot, false);
			b.BeginGroup(GoodId(good), head, expanded: slot.isExpanded);
			if (slot.isExpanded) {
				string prefix = "economy:recipes:" + good + ":";
				if (GraphBuilderControls.Shown(slot.limitPanel)) {
					var limit = slot.limitPanel;
					Limit(b, prefix + "limit", () => ControlLabels.RowLabel(limit.minusButton), () => limit.current,
						limit.input, limit.minusButton, limit.plusButton).WithDetails(Details.Of(model));
				}
				Reserve(b, prefix, good, slot.storageLimitPanel);
				foreach (var workshop in slot.usedSlots)
					if (GraphBuilderControls.Shown(workshop)) Workshop(b, popup, slot, workshop, prefix);
				foreach (var preview in slot.usedPreviewSlots)
					if (GraphBuilderControls.Shown(preview)) Preview(b, slot, preview, prefix);
			}
			b.EndGroup();
		}

		// The button flips the slot, so it is pressed only when the slot is not already as wanted.
		private static void SetExpanded(GlobalRecipeSlot slot, bool expanded) {
			if (slot.isExpanded != expanded && !Press.Left(slot.expandButton)) ControlNodes.Refuse();
		}

		// The counters of the collapsed slot: how many of the listed recipes have each grade, best first.
		private static string Grades(GlobalRecipeSlot slot) {
			var grades = new List<RecipeGradeModel>();
			foreach (var grade in MB.Settings.recipesGrades)
				if (grade.isVisible && slot.CountRecipesWithGrade(grade) > 0) grades.Add(grade);
			grades.Sort((x, y) => y.level.CompareTo(x.level));
			var parts = new List<string>();
			foreach (var grade in grades) {
				int count = slot.CountRecipesWithGrade(grade);
				parts.Add(Localization.Plurals.Text("economy.recipes.graded", count,
					new { count, grade = Localization.Plurals.Text("economy.recipes.grade", grade.level, new { count = grade.level }) }));
			}
			return string.Join(", ", parts);
		}

		// ---- limits ----

		// The frame Enter started an edit of a limit: the edit speaks for itself on that frame.
		private static int _editFrame = -1;

		// A production limit: Left and Right press its minus and plus (Shift ten, Ctrl five, as in the
		// game), Enter types into its field. The game writes no limit as a dash.
		private static NodeVtable Limit(GraphBuilder b, string key, Func<string> label, Func<int> amount, TMP_InputField input, Component minus, Component plus) {
			Func<string> value = () => amount() == 0 ? Loc.T("economy.recipes.unlimited") : amount().ToString();
			var node = ControlNodes.Stepper(label, value, minus, plus);
			// Not live: typing into the field already speaks every change.
			node.Announcements = new List<NodeAnnouncement> {
				GraphNodes.LabelPart(label),
				GraphNodes.ValuePart(value, live: false),
				GraphNodes.DisabledPart(() => Press.Usable(minus) || Press.Usable(plus)),
			};
			var stepped = node.StateText;
			node.StateText = () => _editFrame == Time.frameCount ? null : stepped();
			node.OnActivate = () => {
				_editFrame = Time.frameCount;
				if (!TextEntry.Begin(input, label)) ControlNodes.Refuse();
			};
			b.AddItem(ControlId.Structural(key), node);
			return node;
		}

		// The amount of the good kept back from production: a switch and a number under one label of
		// the game's ("Minimum Reserve"). Typing an amount switches the reserve on or off in the
		// service without the switch noticing, so the state is asked of the service, and a click
		// that only brought the switch back in step is followed by the one the player meant.
		private static void Reserve(GraphBuilder b, string prefix, string good, GlobalRecipeStorageLimitPanel panel) {
			Func<string> label = () => ControlLabels.RowLabel(panel.inputField);
			Func<bool> active = () => GameMB.StoragePrefsService.IsLimitActive(good);
			var button = panel.limitToggle.button;
			if (GraphBuilderControls.Shown(button)) {
				var node = ControlNodes.Toggle(button, active, label);
				var press = node.OnActivate;
				node.OnActivate = () => {
					bool was = active();
					press();
					if (active() == was && Press.CanPress(button)) press();
				};
				b.AddItem(ControlId.Structural(prefix + "reserve"), node);
			}
			if (GraphBuilderControls.Shown(panel.inputField))
				b.AddItem(ControlId.Structural(prefix + "reserve.amount"),
					ControlNodes.TextField(panel.inputField, () => Loc.T("economy.recipes.reserve_amount", new { name = label() }))
						.WithControlDetails(panel));
		}

		// ---- the recipes of a good ----

		private static void Workshop(GraphBuilder b, RecipesPopup popup, GlobalRecipeSlot owner, RecipesPopupWorkshopSlot slot, string prefix) {
			var state = slot.recipe;
			var recipe = slot.GetRecipe();
			var view = slot.recipeSlot;
			string key = prefix + slot.workshop.Base.Id + ":" + state.model;
			var head = ControlNodes.Toggle(view.toggleButton, () => state.active, () => slot.buildingNameText.text);
			Describe(head, owner, recipe, slot.workshop.Base);
			head.WithValue(() => RecipeSections.Cost(view.ingredientsSlots), live: false);
			var workshop = slot.workshop;
			_recipes[ControlId.Structural(key)] = ()
				=> slot.gameObject.activeInHierarchy && ReferenceEquals(slot.recipe, state) && ReferenceEquals(slot.workshop, workshop) ? slot : null;
			b.BeginGroup(ControlId.Structural(key), head);
			Output(b, key, () => view.goodSlot.good, view.timeText);
			if (GraphBuilderControls.Shown(view.limitPanel)) {
				var limit = view.limitPanel;
				Limit(b, key + ":limit", () => Loc.T("economy.recipes.limit"), () => state.limit, limit.input, limit.minusButton, limit.plusButton);
				// Its own limit, or the one set above for every workshop.
				if (GraphBuilderControls.Shown(limit.lockButton)) {
					var own = ControlNodes.Toggle(limit.lockButton, () => state.isLimitLocal, () => Loc.T("economy.recipes.own_limit")).NoDescription();
					own.OnDetails = null; // the tooltip only repeats this line
					b.AddItem(ControlId.Structural(key + ":own"), own);
				}
			} else if (slot.noLimitPanel.activeInHierarchy) {
				// The blight post has no limit of its own; the game says so in this place.
				var text = slot.noLimitPanel.GetComponentInChildren<TMP_Text>(false);
				if (text != null) b.Line(key + ":nolimit", () => text.text);
			}
			int index = 0;
			foreach (var ingredient in view.ingredientsSlots)
				if (GraphBuilderControls.Shown(ingredient)) Ingredient(b, key + ":ingredient:" + index++, ingredient);
			if (view.finalProductButton != null && Press.CanPress(view.finalProductButton)) {
				string product = recipe.producedGood.Name;
				var node = ControlNodes.Button(view.finalProductButton, () => Loc.T("economy.recipes.recipes_for", new { name = recipe.producedGood.DisplayName }));
				Follow(node, popup, product, SearchType.Result);
				b.AddItem(ControlId.Structural(key + ":product"), node.WithDetails(Details.Of(recipe.producedGood)));
			}
			// The game closes the window and opens the building.
			b.AddItem(ControlId.Structural(key + ":go"),
				ControlNodes.Button(slot.previewButton, () => Loc.T("economy.recipes.go")).WithDetails(Details.Of(slot.workshop.Base)));
			b.EndGroup();
		}

		private static void Preview(GraphBuilder b, GlobalRecipeSlot owner, RecipesPopupWorkshopPreviewSlot slot, string prefix) {
			var recipe = slot.recipe;
			var view = slot.recipeSlot;
			string key = prefix + slot.workshop.Name + ":" + recipe.Name;
			var head = GraphNodes.Group(() => slot.buildingNameText.text)
				// The game shows the build button only for a building the player has the blueprint of.
				.WithValue(() => Loc.T(slot.buildButton.gameObject.activeSelf ? "economy.recipes.not_built" : "economy.recipes.no_blueprint"));
			Describe(head, owner, recipe);
			// What one run costs, every alternative named, as on the recipe's page.
			head.WithValue(() => ATSAccessibility.UI.Tooltips.Renderers.Recipes.Ingredients(recipe), live: false);
			var workshop = slot.workshop;
			_recipes[ControlId.Structural(key)] = ()
				=> slot.gameObject.activeInHierarchy && ReferenceEquals(slot.recipe, recipe) && ReferenceEquals(slot.workshop, workshop) ? slot : null;
			b.BeginGroup(ControlId.Structural(key), head);
			Output(b, key, () => view.finalGood.good, view.timeText);
			// Clicking one of these in the game only changes which alternative it pictures: the line
			// names them all.
			for (int i = 0; i < recipe.requiredGoods.Length; i++) {
				var set = recipe.requiredGoods[i];
				b.Line(key + ":ingredient:" + i, () => Loc.T("economy.recipes.ingredient", new { goods = Details.NameOf(set) }))
					.WithDetails(Details.Of(set));
			}
			if (GraphBuilderControls.Shown(slot.buildButton))
				b.AddItem(ControlId.Structural(key + ":build"),
					ControlNodes.Button(slot.buildButton, () => Loc.T("economy.recipes.build")).WithDetails(Details.Of(slot.workshop)));
			b.EndGroup();
		}

		// What a recipe's line says after the building: listed by ingredient, what it makes; its grade.
		// Its page is the recipe as that workshop runs it (its own time and yield) when the building
		// stands, else the bare recipe.
		private static void Describe(NodeVtable head, GlobalRecipeSlot owner, WorkshopRecipeModel recipe, Building building = null) {
			head.WithValue(() => owner.type == SearchType.Ingredient ? recipe.producedGood.DisplayName : null, live: false)
				.WithValue(() => Icons.Stars(recipe.grade.level), live: false)
				.WithDetails(building != null ? Details.Of(new ATSAccessibility.UI.Tooltips.Renderers.RecipeDetails(recipe, building)) : Details.Of(recipe));
		}

		private static void Output(GraphBuilder b, string key, Func<Good> good, TMP_Text time)
			=> b.Line(key + ":output", () => Loc.T("economy.recipes.output", new { goods = Details.NameOf(good()), time = time.text }))
				.WithDetails(Details.Of(good));

		// A slot with alternatives is a button that opens the game's ring of ingredients
		// (IngredientsMenuScreen); a slot with one good is only a line.
		private static void Ingredient(GraphBuilder b, string key, IngredientSlot slot) {
			Func<string> label = () => Loc.T("economy.recipes.ingredient", new { goods = Allowed(slot.state) });
			var node = slot.button.enabled ? ControlNodes.Button(slot.button, label) : GraphNodes.Text(label);
			b.AddItem(ControlId.Structural(key), node
				.WithValue(() => Lacking(slot.highlight) ? Loc.T("economy.recipes.lacking") : null)
				.WithValue(() => RecipeSections.Choices(slot), live: false)
				.WithThing(() => slot.GetGood()));
		}

		// The slot marks an ingredient none of whose allowed goods is in stock.
		private static bool Lacking(GoodsSetSlotHighlight highlight)
			=> highlight != null && (highlight.activeHighlight.gameObject.activeSelf || highlight.lockedHighlight.gameObject.activeSelf);

		// The goods a slot may use, by priority, highest first, as the slot picks its picture.
		private static string Allowed(IngredientState[] options) {
			var names = new List<string>();
			for (int priority = 3; priority >= 0; priority--)
				foreach (var option in options)
					if (option.allowed && option.priority == priority) names.Add(Details.NameOf(option.good));
			return names.Count == 0 ? Loc.T("economy.recipes.ingredient_none") : string.Join(", ", names);
		}

		// ---- the goods related to the picked recipe ----

		private static void Related(GraphBuilder b, RecipesPopup popup) {
			b.BeginStop("related").PushContext(Loc.T("economy.recipes.related"), Loc.T("common.role.list"));
			b.Text(popup.noRelatedGoodsText);
			int open = 0;
			foreach (var slot in popup.relatedGoodsSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				// The game parts the recipe's ingredients with a gap; the goods between two gaps are
				// alternatives of one ingredient.
				int number = 1;
				foreach (var gap in popup.relatedGoodsSpaces)
					if (gap.gameObject.activeSelf && gap.transform.GetSiblingIndex() < slot.transform.GetSiblingIndex()) number++;
				if (number != open) {
					if (open != 0) b.PopContext();
					b.PushContext(Loc.T("economy.recipes.ingredient_number", new { number }));
					open = number;
				}
				RelatedGood(b, popup, slot, number.ToString());
			}
			if (open != 0) b.PopContext();
			if (GraphBuilderControls.Shown(popup.relatedProductSlot)) {
				b.PushContext(Loc.T("economy.recipes.product"));
				RelatedGood(b, popup, popup.relatedProductSlot, "product");
				b.PopContext();
			}
			b.PopContext();
		}

		// Enter goes to an ingredient among the goods made, and to the product among the goods used.
		private static void RelatedGood(GraphBuilder b, RecipesPopup popup, GoodSlotButton slot, string place) {
			string good = slot.good.name;
			var model = MB.Settings.GetGood(good);
			var node = ControlNodes.Button(slot.button, () => model.displayName.Text)
				.WithValue(() => Loc.T("economy.stored", new { amount = GameMB.StorageService.Main.GetAmount(good) }), live: false)
				.WithDetails(Details.Of(model));
			Follow(node, popup, good, ReferenceEquals(slot, popup.relatedProductSlot) ? SearchType.Ingredient : SearchType.Result);
			b.AddItem(ControlId.Structural("economy:recipes:related:" + place + ":" + good), node);
		}

		// The game answers these presses by searching for the good: focus goes to it, in the whole
		// list. A good the game would not list is said to be missing, and the list stays as it is.
		private static void Follow(NodeVtable node, RecipesPopup popup, string good, SearchType type) {
			var press = node.OnActivate;
			node.OnActivate = () => {
				if (!Lists(popup.searchBar, good, type)) {
					Tts.Speak(Loc.T("economy.recipes.none"), interrupt: true);
					return;
				}
				press();
				// The game searches only the category on show. The first one is all goods.
				popup.OnCategoryClicked(popup.categoriesSlots[0]);
				if (Unfilter(popup) != null) Navigation.FocusNode(GoodId(good));
			};
		}

		// Whether the game has a recipe to list for a good, in any category.
		private static bool Lists(RecipesSearchBar bar, string good, SearchType type) {
			string query = bar.query;
			var category = bar.currentCategory;
			bar.query = null;
			bar.currentCategory = null;
			try {
				return (type == SearchType.Ingredient ? bar.GetIngredientsQuery() : bar.GetResultQuery()).ContainsKey(good);
			} finally {
				bar.query = query;
				bar.currentCategory = category;
			}
		}
	}
}
