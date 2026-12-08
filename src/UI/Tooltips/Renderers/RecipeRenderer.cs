using System;
using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Model;
using UnityEngine;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>A recipe as a live building runs it: the page then gives the time and the
	/// amount with that building's bonuses, as the building's own recipe slot shows them. A
	/// screen over a built workshop passes this; a bare recipe model reads its base values.</summary>
	public sealed class RecipeDetails {
		/// <summary>A <see cref="RecipeModel"/> or a <see cref="HearthNeedRecipeModel"/>.</summary>
		public readonly object Recipe;
		public readonly Building Building;

		public RecipeDetails(object recipe, Building building) {
			Recipe = recipe;
			Building = building;
		}
	}

	/// <summary>
	/// A recipe, from any <see cref="RecipeModel"/> or a <see cref="HearthNeedRecipeModel"/>. What
	/// the game's recipe previews show (WorkshopRecipePreview, InstitutionRecipePreview and the
	/// recipe slots of the building panels): the ingredients with every alternative, the product
	/// or the served need, the time, the grade's description, then the buildings that have the
	/// recipe. A bare model reads its base values; a <see cref="RecipeDetails"/> reads the time
	/// and amount in its building. Limits and priorities belong to the building panel.
	/// </summary>
	public sealed class RecipeRenderer: DetailsRenderer {
		public override bool Handles(object thing) => Recipes.Is(thing) || thing is RecipeDetails;

		// The recipe behind either kind of thing, and the live building it is read in, if any.
		private static object Recipe(object thing, out Building building) {
			building = null;
			if (!(thing is RecipeDetails details)) return thing;
			// A building demolished while the page was open: the recipe alone is still true.
			if (details.Building != null && GameData.InSettlement) building = details.Building;
			return details.Recipe;
		}

		public override string Name(object thing) {
			object recipe = Recipe(thing, out Building building);
			return Recipes.Name(recipe, building);
		}

		public override void Render(object thing, DetailsDoc doc) {
			thing = Recipe(thing, out Building building);
			if (!Recipes.Is(thing)) return;
			Ingredients(thing, doc);

			var product = Recipes.Product(thing, out int amount);
			if (product != null) {
				amount = Recipes.Produced(thing, building, product, amount);
				doc.Line(Loc.T("tooltips.recipe.makes", new { good = Recipes.Amount(product, amount) }), product);
			}

			var need = Recipes.Need(thing);
			if (need != null) {
				// The game's own words for a service that takes no goods, as an institution's
				// description writes them after the need's name.
				string name = need.DisplayName;
				if (!Recipes.ConsumesGoods(thing)) name += GameData.Text("Building_Institutions_FreeRecipeDescriptionSuffix");
				doc.Line(Loc.T("tooltips.recipe.serves", new { need = name }), need);
			}

			Times(thing, building, doc);

			if (thing is MineRecipeModel mine && mine.extraProduction != null)
				foreach (GoodRefChance extra in mine.extraProduction) {
					if (extra == null || extra.good == null) continue;
					doc.Line(Loc.T("tooltips.recipe.extra", new {
						good = Recipes.Amount(extra.good, extra.amount),
						chance = MB.TextsService.GetPercentage(Mathf.RoundToInt(extra.chance * 100f)) }), extra.good);
				}

			doc.Text(GradeDescription(thing));

			var buildings = GameData.Settings?.Buildings;
			if (buildings == null) return;
			var makers = new List<object>();
			var names = new List<string>();
			foreach (BuildingModel maker in buildings) {
				if (maker == null || !maker.isActive || maker is RelicModel || !maker.HasAccessTo()) continue;
				if (!Recipes.Has(maker, thing)) continue;
				makers.Add(maker);
				names.Add(maker.displayName.Text);
			}
			if (makers.Count == 0) return;
			// The game's words, from the descriptions of its goods.
			string where = string.Join(", ", names);
			doc.Line(need != null ? Loc.T("tooltips.recipe.used_at", new {
					need = Localization.LocalizationManager.Language == "en" ? need.DisplayName.ToLowerInvariant() : need.DisplayName, buildings = where })
				: thing is WorkshopRecipeModel ? Loc.T("tooltips.recipe.produced_in", new { buildings = where })
				: Loc.T("tooltips.recipe.obtained_in", new { buildings = where }), makers.ToArray());
		}

		// One line per ingredient slot, every alternative a link.
		private static void Ingredients(object thing, DetailsDoc doc) {
			switch (thing) {
				case WorkshopRecipeModel workshop:
					if (workshop.requiredGoods == null) return;
					foreach (GoodsSet set in workshop.requiredGoods) Slot(set, doc);
					return;
				case InstitutionRecipeModel institution:
					if (institution.isGoodConsumed) Slot(institution.requiredGoods, doc);
					return;
				case HearthNeedRecipeModel hearth:
					if (hearth.isGoodConsumed && hearth.requiredGood != null && hearth.requiredGood.good != null)
						doc.Line(Loc.T("tooltips.recipe.uses", new { goods = Details.NameOf(hearth.requiredGood) }),
							hearth.requiredGood);
					return;
			}
		}

		private static void Slot(GoodsSet set, DetailsDoc doc) {
			string goods = GoodsSetRenderer.NameOf(set);
			if (string.IsNullOrEmpty(goods)) return;
			var links = new List<object>();
			foreach (GoodRef alternative in set.goods)
				if (alternative != null && alternative.good != null) links.Add(alternative);
			doc.Line(Loc.T("tooltips.recipe.uses", new { goods }), links.ToArray());
		}

		private static void Times(object thing, Building building, DetailsDoc doc) {
			if (thing is FarmRecipeModel farm) {
				// A live farm's slot divides both by the farm's own rates.
				var live = building as Farm;
				doc.Fact(Loc.T("tooltips.recipe.planting_time"),
					GameData.MinSec(live != null ? farm.plantingTime / live.GetPlantingRate() : farm.plantingTime));
				doc.Fact(Loc.T("tooltips.recipe.harvest_time"),
					GameData.MinSec(live != null ? farm.harvestTime / live.GetHarvestingRate() : farm.harvestTime));
				return;
			}
			float time = Recipes.Time(thing, building);
			if (time >= 0f) doc.Fact(Loc.T("tooltips.recipe.time"), GameData.MinSec(time));
		}

		// What the game shows on hovering a recipe's grade. A hut's recipe has its own text and
		// the game asks for it even when it has none, which gives a placeholder: left out here.
		private static string GradeDescription(object thing) {
			switch (thing) {
				case GathererHutRecipeModel hut:
					return hut.gradeDesc != null && hut.gradeDesc.HasText ? hut.GetGradeDescription() : null;
				case FishingHutRecipeModel hut:
					return hut.gradeDesc != null && hut.gradeDesc.HasText ? hut.GetGradeDescription() : null;
				case RecipeModel recipe:
					return HasDescription(recipe.grade) ? recipe.GetGradeDescription() : null;
				case HearthNeedRecipeModel hearth:
					return HasDescription(hearth.grade) ? hearth.grade.description.Text : null;
				default:
					return null;
			}
		}

		private static bool HasDescription(RecipeGradeModel grade) =>
			grade != null && grade.description != null && grade.description.HasText;
	}

	/// <summary>
	/// One ingredient slot of a recipe or an upgrade: goods of which any one will do. Its name is
	/// "3 Wood or 2 Planks" and its page lists each alternative as a link. A slot with a single
	/// good is that good.
	/// </summary>
	public sealed class GoodsSetRenderer: DetailsRenderer<GoodsSet> {
		protected override string Name(GoodsSet set) => NameOf(set);

		protected override void Render(GoodsSet set, DetailsDoc doc) {
			var alternatives = Alternatives(set);
			if (alternatives.Count == 1) {
				// A lone line repeating the title would be dropped as a repeat: show the good itself.
				DetailsRenderers.For(alternatives[0])?.Render(alternatives[0], doc);
				return;
			}
			foreach (GoodRef alternative in alternatives) doc.Link(alternative);
		}

		/// <summary>"3 Wood or 2 Planks". Null for an empty slot.</summary>
		public static string NameOf(GoodsSet set) {
			string name = null;
			foreach (GoodRef alternative in Alternatives(set)) {
				string good = Details.NameOf(alternative);
				if (string.IsNullOrEmpty(good)) continue;
				name = name == null ? good : Loc.T("tooltips.recipe.or", new { goods = name, good });
			}
			return name;
		}

		private static List<GoodRef> Alternatives(GoodsSet set) {
			var alternatives = new List<GoodRef>();
			if (set == null || set.goods == null) return alternatives;
			foreach (GoodRef alternative in set.goods)
				if (alternative != null && alternative.good != null) alternatives.Add(alternative);
			return alternatives;
		}
	}

	/// <summary>
	/// The game has ten recipe classes with no common shape: this reads what each one makes or
	/// serves, and which recipes a building has. A recipe is a <see cref="RecipeModel"/> or a
	/// <see cref="HearthNeedRecipeModel"/>, which is not one.
	/// </summary>
	internal static class Recipes {
		public static bool Is(object thing) => thing is RecipeModel || thing is HearthNeedRecipeModel;

		/// <summary>The good a recipe makes and how many, or null for one that serves a need.</summary>
		public static GoodModel Product(object recipe, out int amount) {
			amount = 0;
			switch (recipe) {
				case WorkshopRecipeModel made: return Of(made.producedGood, out amount);
				case CampRecipeModel made: return Of(made.refGood, out amount);
				case GathererHutRecipeModel made: return Of(made.refGood, out amount);
				case FishingHutRecipeModel made: return Of(made.refGood, out amount);
				case FarmRecipeModel made: return Of(made.producedGood, out amount);
				case CollectorRecipeModel made: return Of(made.producedGood, out amount);
				case MineRecipeModel made: return Of(made.producedGood, out amount);
				case RainCatcherRecipeModel made:
					amount = made.amount;
					return made.water != null ? made.water.good : null;
				default: return null;
			}
		}

		private static GoodModel Of(GoodRef good, out int amount) {
			amount = good != null ? good.amount : 0;
			return good?.good;
		}

		/// <summary>How long one round of a recipe takes, in seconds: in a live building the time its
		/// recipe slot shows, with the building's bonuses. Negative for a recipe with no such time
		/// (a service; a farm, which has two).</summary>
		public static float Time(object thing, Building building) {
			float time;
			switch (thing) {
				case WorkshopRecipeModel recipe: time = recipe.productionTime; break;
				case CampRecipeModel recipe: time = recipe.productionTime; break;
				case GathererHutRecipeModel recipe: time = recipe.productionTime; break;
				case FishingHutRecipeModel recipe: time = recipe.productionTime; break;
				case CollectorRecipeModel recipe: time = recipe.productionTime; break;
				case MineRecipeModel recipe: time = recipe.productionTime; break;
				case RainCatcherRecipeModel recipe: time = recipe.productionTime; break;
				default: return -1f;
			}
			return building != null && GameData.InSettlement && thing is RecipeModel model
				? GameMB.EffectsService.GetBuildingProductionTime(building, model, time) : time;
		}

		/// <summary>A recipe's ingredients with every alternative: "3 Wood or 2 Reed, 1 Parts". Null
		/// when it takes none.</summary>
		public static string Ingredients(object recipe) {
			var slots = new List<string>();
			if (recipe is WorkshopRecipeModel workshop && workshop.requiredGoods != null)
				foreach (GoodsSet set in workshop.requiredGoods) slots.Add(GoodsSetRenderer.NameOf(set));
			else if (recipe is InstitutionRecipeModel institution && institution.isGoodConsumed)
				slots.Add(GoodsSetRenderer.NameOf(institution.requiredGoods));
			else if (recipe is HearthNeedRecipeModel hearth && hearth.isGoodConsumed && hearth.requiredGood?.good != null)
				slots.Add(Details.NameOf(hearth.requiredGood));
			slots.RemoveAll(string.IsNullOrEmpty);
			return slots.Count == 0 ? null : string.Join(", ", slots);
		}

		/// <summary>The need a service recipe serves, or null for one that makes a good.</summary>
		public static NeedModel Need(object recipe) {
			switch (recipe) {
				case InstitutionRecipeModel service: return service.servedNeed;
				case HearthNeedRecipeModel service: return service.servedNeed;
				default: return null;
			}
		}

		/// <summary>False for a service that takes no goods.</summary>
		public static bool ConsumesGoods(object recipe) {
			switch (recipe) {
				case InstitutionRecipeModel service: return service.isGoodConsumed;
				case HearthNeedRecipeModel service: return service.isGoodConsumed;
				default: return true;
			}
		}

		public static RecipeGradeModel Grade(object recipe) {
			switch (recipe) {
				case RecipeModel model: return model.grade;
				case HearthNeedRecipeModel hearth: return hearth.grade;
				default: return null;
			}
		}

		/// <summary>The amount a recipe makes: in a live building what its recipe slot shows,
		/// with the building's bonuses, otherwise the recipe's own.</summary>
		public static int Produced(object recipe, Building building, GoodModel product, int amount) {
			if (building == null || product == null || amount <= 0 || !(recipe is RecipeModel model)) return amount;
			return GameMB.EffectsService.GetProduction(building, new Good(product.Name, amount), model).amount;
		}

		/// <summary>"10 Planks, 2 stars", or the served need with its grade.</summary>
		public static string Name(object recipe, Building building = null) {
			var product = Product(recipe, out int amount);
			amount = Produced(recipe, building, product, amount);
			string name = product != null ? Amount(product, amount) : Need(recipe)?.DisplayName;
			if (string.IsNullOrEmpty(name)) return null;
			// The game writes a grade next to a product only when the grade has an icon for text.
			var grade = Grade(recipe);
			// A hearth service has the lowest grade for form's sake: "0 stars" says nothing.
			return grade != null && grade.textIcon != null && !(recipe is HearthNeedRecipeModel && grade.level == 0)
				? Loc.T("tooltips.recipe.name_grade", new { name, grade = Icons.Stars(grade.level) })
				: name;
		}

		/// <summary>"10 Planks", or the bare name when no amount is given.</summary>
		public static string Amount(GoodModel good, int amount) {
			string name = good.displayName.Text;
			return amount > 0 ? GameData.Amount(amount, name) : name;
		}

		/// <summary>A building's recipes in the game's order: in a settlement the ones it has in
		/// this game, which effects can change, as the game's own lists do; elsewhere the
		/// model's.</summary>
		public static List<object> Of(BuildingModel building) {
			var recipes = new List<object>();
			if (building is HearthModel hearth) {
				AddAll(recipes, hearth.recipes);
				AddAll(recipes, hearth.extraRecipes);
				return recipes;
			}
			var models = Static(building);
			if (models == null) return recipes;
			if (!GameData.InSettlement) {
				AddAll(recipes, models);
				return recipes;
			}
			foreach (string name in GameMB.RecipesService.GetRecipesFor(building.Name))
				recipes.Add(GameData.Settings.GetRecipe(name));
			return recipes;
		}

		/// <summary>Whether a building has a recipe. Unlike <see cref="Of"/> this never makes the
		/// game set up its list for a building it has not met yet: it is asked of every building.</summary>
		public static bool Has(BuildingModel building, object recipe) {
			if (recipe is HearthNeedRecipeModel)
				return building is HearthModel hearth
					&& (Contains(hearth.recipes, recipe) || Contains(hearth.extraRecipes, recipe));
			var models = Static(building);
			if (models == null) return false;
			if (GameData.InSettlement && recipe is RecipeModel model
				&& GameMB.StateService.Buildings.recipes.TryGetValue(building.Name, out List<string> names))
				return names.Contains(model.Name);
			return Contains(models, recipe);
		}

		// The model's own recipes, for the kinds of building the game's RecipesService knows.
		internal static RecipeModel[] Static(BuildingModel building) {
			switch (building) {
				case WorkshopModel model: return model.recipes;
				case BlightPostModel model: return model.recipes;
				case CampModel model: return model.recipes;
				case GathererHutModel model: return model.recipes;
				case FishingHutModel model: return model.recipes;
				case FarmModel model: return model.recipes;
				case CollectorModel model: return model.recipes;
				case MineModel model: return model.recipes;
				case RainCatcherModel model: return model.recipes;
				case InstitutionModel model: return model.recipes;
				default: return null;
			}
		}

		private static void AddAll(List<object> recipes, object[] models) {
			if (models == null) return;
			foreach (object model in models)
				if (Details.Present(model)) recipes.Add(model);
		}

		private static bool Contains(object[] models, object recipe) =>
			models != null && Array.IndexOf(models, recipe) >= 0;
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	public static partial class DetailsDev {
		/// <summary>The recipe with this model name, or the first whose name contains the text,
		/// ignoring case.</summary>
		public static RecipeModel Recipe(string name) {
			var recipes = GameData.Settings.recipes;
			foreach (var recipe in recipes)
				if (recipe.Name == name) return recipe;
			foreach (var recipe in recipes)
				if (recipe.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return recipe;
			return null;
		}

		/// <summary>The recipe at this place in a building's list (the building as
		/// <see cref="Building"/> finds it), counting from 0. Reaches every kind of recipe,
		/// a hearth's included, without knowing its name.</summary>
		public static object RecipeOf(string building, int index) {
			var model = Building(building);
			if (model == null) return null;
			var recipes = Renderers.Recipes.Of(model);
			return index >= 0 && index < recipes.Count ? recipes[index] : null;
		}

		/// <summary>An ingredient slot of a workshop recipe (the recipe as <see cref="Recipe"/>
		/// finds it), counting from 0.</summary>
		public static GoodsSet Ingredients(string recipe, int slot) {
			var sets = (Recipe(recipe) as WorkshopRecipeModel)?.requiredGoods;
			return sets != null && slot >= 0 && slot < sets.Length ? sets[slot] : null;
		}

		/// <summary>The recipe at this index of a live building, read in that building.</summary>
		public static Renderers.RecipeDetails RecipeIn(string buildingName, int index) {
			var building = LiveBuilding(buildingName);
			var recipe = RecipeOf(building != null ? building.BuildingModel.Name : buildingName, index);
			return building != null && recipe != null ? new Renderers.RecipeDetails(recipe, building) : null;
		}
	}
}
#endif
