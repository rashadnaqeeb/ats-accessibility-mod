using System;
using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite.Buildings;
using Eremite.Buildings.UI;
using Eremite.View.HUD;
using UnityEngine;

namespace ATSAccessibility.Screens.Buildings {
	/// <summary>
	/// A building's recipes: a list, one line per recipe. Enter on the line turns the recipe on or
	/// off (the slot's own toggle button). Right expands it into its own lines: what it produces,
	/// its priority, its limit, its ingredients, and whatever else that kind of slot shows. On a
	/// number Left and Right change it through the slot's own minus and plus buttons; with Shift
	/// or Ctrl held it is the game's Shift or Ctrl and click.
	///
	/// Every node of a recipe is identified by the recipe's state object, not by the slot: the
	/// game hands the slots out again in priority order when a priority changes, and focus then
	/// follows the recipe to its new place.
	/// </summary>
	public static class RecipeSections {
		/// <summary>Declare a panel's recipe slots. Works for every slot class built on the game's
		/// <c>BaseRecipeSlot</c>.</summary>
		public static void Recipes<T>(GraphBuilder b, IEnumerable<T> slots) where T : BaseRecipeSlot {
			if (slots == null) return;
			foreach (var slot in slots) Recipe(b, slot);
		}

		/// <summary>One recipe with the lines of its slot class.</summary>
		public static void Recipe(GraphBuilder b, BaseRecipeSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.recipeState == null) return;
			var recipe = slot.recipeState;
			Begin(b, slot);
			Output(b, slot);
			switch (slot) {
				case WorkshopRecipeSlot workshop:
					if (workshop.prioPanel != null)
						Priority(b, recipe, workshop.prioPanel, workshop.prioPanel.minusButton, workshop.prioPanel.plusButton);
					Limit(b, recipe, workshop.limitPanel);
					Ingredients(b, workshop.ingredientsSlots);
					AllRecipes(b, recipe, workshop.finalProductButton);
					break;
				case BlightPostRecipeSlot post:
					Limit(b, recipe, post.limitPanel);
					Ingredients(b, post.ingredientsSlots);
					AllRecipes(b, recipe, post.finalProductButton);
					break;
				case GathererHutRecipeSlot hut:
					Priority(b, recipe, hut.prioPanel);
					break;
				case FishingHutRecipeSlot fishing:
					Priority(b, recipe, fishing.prioPanel);
					break;
				case FarmRecipeSlot farm:
					b.Line(recipe, "planting", () => BuildingNodes.Fact(Loc.T("buildings.recipe.planting"), farm.plantingTime.text));
					b.Line(recipe, "harvesting", () => BuildingNodes.Fact(Loc.T("buildings.recipe.harvesting"), farm.harvestingTime.text));
					break;
				case MineRecipeSlot mine:
					b.Line(recipe, "charges", () => BuildingNodes.Fact(Loc.T("buildings.recipe.charges"), mine.progressText.text));
					break;
			}
			End(b);
		}

		/// <summary>Open a recipe: its line, a switch that is also the head of its group. For a
		/// slot class this file does not know, call this, declare the slot's own lines with the
		/// methods below, then <see cref="End"/>.</summary>
		public static void Begin(GraphBuilder b, BaseRecipeSlot slot) {
			var head = ControlNodes.Toggle(slot.toggleButton, () => slot.toggleCheckmark.activeSelf, () => slot.nameText.text);
			// The recipe as this building runs it: the time and amount with the building's bonuses.
			head.OnDetails = Details.Of(() => new RecipeDetails(slot.recipeModel, slot.building));
			// The numbers the slot shows beside the switch. Read on arrival only: they have lines of
			// their own inside the recipe.
			var limit = (slot as WorkshopRecipeSlot)?.limitPanel ?? (BaseRecipeLimitPanel)(slot as BlightPostRecipeSlot)?.limitPanel;
			if (limit != null)
				head.WithValue(() => !GraphBuilderControls.Shown(limit) || limit.Limit <= 0 ? null
					: Loc.T(limit.IsLimitLocal ? "buildings.recipe.limited" : "buildings.recipe.limited_shared", new { limit = limit.Limit }), live: false);
			var ingredients = (slot as WorkshopRecipeSlot)?.ingredientsSlots ?? (slot as BlightPostRecipeSlot)?.ingredientsSlots;
			if (ingredients != null) head.WithValue(() => Cost(ingredients), live: false);
			if (slot is MineRecipeSlot mine)
				head.WithValue(() => BuildingNodes.Fact(Loc.T("buildings.recipe.charges"), mine.progressText.text), live: false);
			b.BeginGroup(BuildingNodes.Id(slot.recipeState, "recipe"), head);
		}

		public static void End(GraphBuilder b) => b.EndGroup();

		/// <summary>What one run gives and how long it takes, as the slot shows them (with the
		/// building's bonuses counted in).</summary>
		public static void Output(GraphBuilder b, BaseRecipeSlot slot) {
			var product = slot.goodSlot;
			if (product == null) return;
			b.Line(slot.recipeState, "output", () => {
				string goods = Spoken.Good(product.good);
				return GraphBuilderControls.Shown(slot.timeText) && !string.IsNullOrWhiteSpace(slot.timeText.text)
					? Loc.T("buildings.recipe.output_timed", new { goods, time = slot.timeText.text })
					: Loc.T("buildings.recipe.output", new { goods });
			}).WithThing(() => product.good);
		}

		/// <summary>The priority of a recipe among the building's recipes, 0 to 3. Shift and Ctrl
		/// mean nothing here: the game's buttons step by one.</summary>
		public static void Priority(GraphBuilder b, RecipeState recipe, RecipePrioPanel panel) {
			if (panel != null) Priority(b, recipe, panel, panel.minusButton, panel.plusButton);
		}

		public static void Priority(GraphBuilder b, RecipeState recipe, Component panel, Component minus, Component plus) {
			if (!GraphBuilderControls.Shown(panel)) return;
			// The value is the recipe's own, not the counter's text: a step can make the game deal
			// the slots out again in priority order, and this slot's counter then shows another
			// recipe's number.
			b.AddItem(BuildingNodes.Id(recipe, "priority"),
				ControlNodes.Stepper(() => Loc.T("buildings.priority"), () => GameData.Signed(recipe.prio), minus, plus));
		}

		/// <summary>The production limit: Left and Right step it (Shift ten, Ctrl five, as in the
		/// game), Enter types a number into the game's own field. Under it, where the game has
		/// one, the switch between the building's own limit and the limit shared by all buildings.</summary>
		public static void Limit(GraphBuilder b, object recipe, BaseRecipeLimitPanel limit) {
			if (!GraphBuilderControls.Shown(limit)) return;
			Func<string> name = () => Loc.T("buildings.recipe.limit");
			// The game writes no limit as a dash.
			Func<string> value = () => limit.Limit == 0 ? Loc.T("buildings.recipe.limit.none") : limit.input.text;
			var node = ControlNodes.Stepper(name, value, limit.minusButton, limit.plusButton);
			// The value is read on arrival and after each step, not watched: typing into the field
			// already speaks every change and the result.
			node.Announcements = new List<NodeAnnouncement> {
				GraphNodes.LabelPart(name),
				GraphNodes.ValuePart(value, live: false),
				GraphNodes.DisabledPart(() => Press.Usable(limit.minusButton) || Press.Usable(limit.plusButton)),
			};
			var afterStep = node.StateText;
			node.StateText = () => _editFrame == Time.frameCount ? null : afterStep();
			node.OnActivate = () => {
				_editFrame = Time.frameCount;
				if (!TextEntry.Begin(limit.input, name)) ControlNodes.Refuse();
			};
			b.AddItem(BuildingNodes.Id(recipe, "limit"), node);

			// The blight post's limit is always the shared one: its lock is shown but dead.
			if (Press.CanPress(limit.lockButton)) {
				// Its tooltip only repeats the name and the state (and in some languages says the opposite).
				var own = ControlNodes.Toggle(limit.lockButton, () => limit.IsLimitLocal, () => Loc.T("buildings.recipe.limit.own")).NoDescription();
				own.OnDetails = null;
				b.AddItem(BuildingNodes.Id(recipe, "limit.own"), own);
			}
		}

		// The frame Enter started an edit of a limit: the edit speaks for itself on that frame.
		private static int _editFrame = -1;

		/// <summary>The ingredient slots of a recipe. A slot with alternatives is a button that
		/// opens the game's ring of ingredients, where each is allowed or forbidden; a slot with
		/// one good is only a line.</summary>
		public static void Ingredients(GraphBuilder b, IList<IngredientSlot> slots) {
			if (slots == null) return;
			foreach (var slot in slots) {
				if (!GraphBuilderControls.Shown(slot) || slot.state == null) continue;
				var ingredient = slot;
				Func<string> label = () => Loc.T("buildings.recipe.ingredient", new { goods = Allowed(ingredient.state) });
				// The slot marks an ingredient no allowed good of which is in stock.
				Func<string> lacking = () => Lacking(ingredient.highlight) ? Loc.T("buildings.cost.lacking") : null;
				Action details = Details.Of(() => ingredient.GetGood());
				var node = ingredient.button.enabled ? ControlNodes.Button(ingredient.button, label) : GraphNodes.Text(label);
				// Keyed by the recipe's own ingredient list, so it moves with the recipe.
				b.AddItem(BuildingNodes.Id(ingredient.state, "ingredient"), node.WithValue(lacking)
					.WithValue(() => Choices(ingredient), live: false).WithDetails(details));
			}
		}

		/// <summary>What one run costs, for the recipe's own line: each ingredient's allowed goods, the
		/// one the workers take first leading, with "not enough" after one the game marks as short
		/// ("2 Grain or 2 Wheat, not enough, 1 Drizzle Water"). An ingredient with every good
		/// switched off says so.</summary>
		internal static string Cost(IEnumerable<IngredientSlot> slots) {
			var parts = new List<string>();
			foreach (var slot in slots) {
				if (!GraphBuilderControls.Shown(slot) || slot.state == null) continue;
				string goods = AnyOf(slot.state);
				if (goods == null) parts.Add(Loc.T("buildings.recipe.ingredient", new { goods = Loc.T("buildings.recipe.ingredient.none") }));
				else parts.Add(Spoken.Join(goods, Lacking(slot.highlight) ? Loc.T("buildings.cost.lacking") : null));
			}
			return parts.Count == 0 ? null : string.Join(", ", parts);
		}

		// The allowed goods with their amounts, highest priority first, as "2 Grain or 2 Wheat". Null when none is allowed.
		private static string AnyOf(IngredientState[] options) {
			string goods = null;
			for (int priority = 3; priority >= 0; priority--)
				foreach (var option in options)
					if (option.allowed && option.priority == priority)
						goods = goods == null ? Spoken.Good(option.good) : Loc.T("tooltips.recipe.or", new { goods, good = Spoken.Good(option.good) });
			return goods;
		}

		/// <summary>"1 alternative": the goods of an ingredient that are switched off. Those allowed
		/// are in its line.</summary>
		internal static string Choices(IngredientSlot slot)
			=> slot.state != null && slot.state.Length > 1 ? Spoken.Alternatives(slot.state.Count(option => !option.allowed)) : null;

		/// <summary>Whether the game marks a slot's good as short.</summary>
		internal static bool Lacking(GoodsSetSlotHighlight highlight)
			=> highlight != null && (highlight.activeHighlight.gameObject.activeSelf || highlight.lockedHighlight.gameObject.activeSelf);

		// The goods a slot may use, the one the workers take first leading, as the slot's own icon
		// picks it: by priority, highest first.
		private static string Allowed(IngredientState[] options) {
			var names = new List<string>();
			for (int priority = 3; priority >= 0; priority--)
				foreach (var option in options)
					if (option.allowed && option.priority == priority) names.Add(Spoken.Good(option.good));
			return names.Count == 0 ? Loc.T("buildings.recipe.ingredient.none") : string.Join(", ", names);
		}

		/// <summary>The slot's button that opens the game's recipes window on the product.</summary>
		public static void AllRecipes(GraphBuilder b, object recipe, Component button) {
			if (!GraphBuilderControls.Shown(button)) return;
			b.AddItem(BuildingNodes.Id(recipe, "all"), ControlNodes.Button(button, () => Loc.T("buildings.recipe.all")));
		}
	}
}
