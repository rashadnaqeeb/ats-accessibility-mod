using System;
using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Model;
using UnityEngine;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// A building, from any <see cref="BuildingModel"/> or a live <see cref="Building"/> on the
	/// map. Glade events (<see cref="RelicModel"/>, <see cref="Relic"/>) have their own renderer.
	///
	/// The facts are those of the game's build tooltip (BuildButtonTooltip: description or the
	/// reason it cannot be built, count, cost against storage, recipes compared with what the
	/// player owns), its map tooltip (BuildingTooltip: category) and its encyclopedia page
	/// (BuildingPreview: size, moving, workplaces, specializations, construction time, recipes,
	/// upgrades, the species it belongs to). A live building says its own state in place of the
	/// cost: construction progress, workers, the upgrades bought.
	/// </summary>
	public sealed class BuildingRenderer: DetailsRenderer {
		public override bool Handles(object thing) =>
			(thing is BuildingModel && !(thing is RelicModel)) || (thing is Building && !(thing is Relic));

		private static BuildingModel Model(object thing, out Building building) {
			building = thing as Building;
			return building != null ? building.BuildingModel : thing as BuildingModel;
		}

		public override string Name(object thing) {
			var model = Model(thing, out _);
			return model != null ? model.displayName.Text : null;
		}

		public override void Quick(object thing, DetailsDoc doc) {
			if (thing is Building building && GameData.InSettlement) QuickBuilding.Write(building, doc);
			else Render(thing, doc);
		}

		public override void Render(object thing, DetailsDoc doc) {
			var model = Model(thing, out Building building);
			if (model == null) return;
			bool settled = GameData.InSettlement;
			bool live = building != null;
			bool underConstruction = live && !building.BuildingState.finished;

			// The build tooltip shows the reason in place of the description; a page has room for both.
			if (!live && settled && !model.CanConstruct()) doc.Text(model.GetConstructionBlockDesc());
			// A few buildings have another text in the build tooltip than in the encyclopedia.
			if (!live && model.hasTooltipDesription) doc.Text(model.tooltipDescription.Text);
			doc.Text(model.Description);
			// The mark on a blueprint an order rewards or asks for.
			if (!live && settled && GameMB.ReputationRewardsService.IsAnyOrderReward(model)) doc.Line(Loc.T("choices.blueprints.wanted"));

			if (underConstruction) Construction(building, doc);
			else if (live && settled) Standing(building, doc);
			if (live && building.BuildingState.isSleeping) doc.Line(Loc.T("tooltips.building.paused"));

			if (model.category != null)
				doc.Line(model.category.displayName.Text);

			if (!live) {
				if (settled) {
					int built = model.showAggregateAmount
						? GameMB.ConstructionService.GetAggregatedAmount(model)
						: GameMB.BuildingsService.GetBuildingAmount(model);
					doc.Line(GameData.Text("GameUI_BuildingSlotTooltip_BuildingCounter", built));
				}
				Cost(model, doc);
			}

			SizeAndMoving(model, building, doc);

			if (building is ProductionBuilding workplace && workplace.Workplaces != null && workplace.Workplaces.Length > 0)
				doc.Line(Loc.T("tooltips.building.workers", new {
					count = workplace.CountWorkers(), places = workplace.Workplaces.Length }));
			else if (model.WorkplacesCount > 0)
				doc.Fact(Loc.T("tooltips.workplaces"), model.WorkplacesCount.ToString());

			Specializations(model, building, doc);

			if ((!live || underConstruction) && model.RequiresConstruction && model.constructionPerSec > 0f)
				doc.Fact(Loc.T("tooltips.building.construction_time"),
					GameData.MinSec(Mathf.RoundToInt(1f / model.constructionPerSec)));

			Housing(model, building, doc);

			// The encyclopedia's species marker: the building comes with one species.
			var races = GameData.Settings?.Races;
			if (races != null)
				foreach (RaceModel race in races) {
					if (race == null || race.racialBuildings == null || !race.HasAccessTo()) continue;
					if (Array.IndexOf(race.racialBuildings, model) < 0) continue;
					doc.Line(GameData.Text("MenuUI_Buildings_LockedByRaceIcon_Tooltip_Desc", race.pluralName.Text), race);
					break;
				}

			// Under the encyclopedia's headings.
			RecipeLines(model, building, doc);
			Effects(model, doc);
			Upgrades(model, building, doc);
		}

		// What the building panel shows of a construction site: progress and the goods delivered.
		internal static void Construction(Building building, DetailsDoc doc, bool missingOnly = false) {
			var state = building.BuildingState;
			int percent = Mathf.Clamp(Mathf.FloorToInt(state.buildingProgress * 100f), 0, 100);
			doc.Line(Loc.T("tooltips.building.under_construction", new { progress = MB.TextsService.GetPercentage(percent) }));
			if (!GameData.InSettlement || state.deliveredGoods == null) return;
			foreach (Good good in GameMB.ConstructionService.GetConstructionCostFor(building.BuildingModel))
				if (!missingOnly || state.deliveredGoods.GetAmount(good.name) < good.amount)
					doc.Line(Loc.T("tooltips.building.delivered", new {
						delivered = state.deliveredGoods.GetAmount(good.name), good = Details.NameOf(good) }), good);
			MapObjectText.Priority(doc, state.constructionPriority);
		}

		// What a sighted player sees on the map of a building that has no text for it: the way a
		// guidepost points, the crop on a field. And the ore a mine stands on with the charges it
		// can reach, which its panel shows recipe by recipe.
		internal static void Standing(Building building, DetailsDoc doc) {
			switch (building) {
				case Decoration post when post.view is SealGuidepostView view && GameMB.GameSealService.IsSealedBiome():
					// As the view turns the post, clockwise from north.
					Vector3 way = view.GetCenter(view.GetTargetField()) - view.Position;
					int degrees = Mathf.RoundToInt(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
					doc.Line(Loc.T("tooltips.building.pointing", new { degrees = (degrees + 360) % 360 }));
					break;
				case Farmfield field:
					if (field.IsSeeded()) doc.Line(Loc.T("tooltips.building.seeded", new { crop = GameData.Settings.GetGood(field.state.plant.good.name).displayName.Text }), field.state.plant.good);
					else doc.Line(Loc.T(field.IsPlowed() ? "tooltips.building.plowed" : "tooltips.building.empty_field"));
					break;
				case Mine mine:
					Ores(mine, doc);
					break;
			}
		}

		private static void Ores(Mine mine, DetailsDoc doc) {
			// One ore object per tile under the mine: added up by kind.
			var sums = new Dictionary<OreModel, Vector2Int>();
			foreach (var ore in mine.GetOreUnderMine()) {
				if (ore == null) continue;
				sums.TryGetValue(ore.Model, out Vector2Int sum);
				sums[ore.Model] = sum + new Vector2Int(ore.GetAvailableChargesFor(mine), ore.GetMaxChargesFor(mine));
			}
			foreach (var ore in sums)
				doc.Line(Loc.T("tooltips.building.mine_ore", new {
					ore = ore.Key.displayName.Text, charges = ore.Value.x, max = ore.Value.y }), ore.Key);
		}

		// The cost as the build tooltip shows it, each good against the amount in storage. Outside
		// a settlement there is no storage and no cost modifier: the model's own cost, as in the
		// encyclopedia.
		private static void Cost(BuildingModel model, DetailsDoc doc) {
			if (!GameData.InSettlement) {
				if (model.requiredGoods == null) return;
				foreach (GoodRef good in model.requiredGoods)
					if (good != null && good.good != null)
						doc.Line(Loc.T("tooltips.building.cost", new { good = Details.NameOf(good) }), good);
				return;
			}
			var storage = GameMB.StorageService.GetStorage();
			foreach (Good good in GameMB.ConstructionService.GetConstructionCostFor(model)) {
				int stored = storage.GetAmount(good.name);
				string name = Details.NameOf(good);
				doc.Line(stored >= good.amount
					? Loc.T("tooltips.building.cost_stored", new { good = name, stored })
					: Loc.T("tooltips.building.cost_short", new { good = name, stored }), good);
			}
		}

		/// <summary>The two sentences the encyclopedia ends every building's description with:
		/// its size and whether it can be moved. Glade events have them too.</summary>
		internal static void SizeAndMoving(BuildingModel model, Building building, DetailsDoc doc) {
			doc.Line(GameData.Text("GameUI_BuildingPreview_Size", model.size.x, model.size.y));
			doc.Line(MoveText(model, building));
		}

		// The encyclopedia's sentence about moving; in a settlement by the game's own rule, which
		// effects can change, and for a live building by its own state.
		private static string MoveText(BuildingModel model, Building building) {
			bool movable = model.movable;
			bool free = !model.HasMovingCost();
			if (GameData.InSettlement) {
				var construction = GameMB.ConstructionService;
				movable = building != null ? construction.CanBeMoved(building) : construction.CanBeMoved(model);
				free = building != null
					? !construction.HasMovingCost(building)
					: free || GameMB.EffectsService.IsMovingAllBuildingsEnabled();
			}
			if (!movable) return GameData.Text("GameUI_BuildingPreview_UnmovableDesc");
			if (free) return GameData.Text("GameUI_BuildingPreview_FreeToMoveDesc");
			return GameData.Text("GameUI_BuildingPreview_MovableCostDesc", model.movingCost.ToIconString());
		}

		// The game's "Specialization:" header with the tags it draws as icons, a line each: for a
		// model the fixed ones, for a live building the ones active now. Each says what the bonus
		// is, as the icon's tooltip does, and which species have it: those living here, or outside
		// a settlement all of them.
		internal static void Specializations(BuildingModel model, Building building, DetailsDoc doc) {
			if (model.tags == null) return;
			foreach (BuildingTagModel tag in model.tags) {
				if (tag == null || !tag.ShouldBeShown()) continue;
				if (building != null ? !building.IsTagActive(tag) : tag.IsDynamic) continue;
				var words = new List<string> { tag.longTooltip.Text.Replace('\n', ' ') };
				var species = new List<object>();
				foreach (RaceModel race in GameData.Settings.Races) {
					if (race == null || !race.HasAccessTo() || Map.Tools.WorkerKeys.CharacteristicFor(race, tag) == null) continue;
					if (GameData.InSettlement && GameMB.VillagersService.GetAliveRaceAmount(race.Name) <= 0) continue;
					words.Add(race.pluralName.Text);
					species.Add(race);
				}
				doc.Line(GameData.Text("GameUI_BuildingPanel_SpecializationHeader") + " " + string.Join(", ", words), species.ToArray());
			}
		}

		// One line per recipe, each a link to the recipe, with its ingredients and time as the
		// encyclopedia's page for the building draws them. In a settlement a workshop's or an
		// institution's recipe says how it compares with the best the player already has, as
		// the markers of the build tooltip do.
		private static void RecipeLines(BuildingModel model, Building building, DetailsDoc doc) {
			// A hearth's "recipes" are the needs villagers meet while resting there and the services
			// the Commons could offer. The game lists neither as something the hearth makes.
			if (model is HearthModel) return;
			var recipes = Recipes.Of(model);
			if (recipes.Count == 0) return;
			Dictionary<string, int> owned = null;
			if (GameData.InSettlement) {
				if (model is WorkshopModel) owned = OwnedWorkshopGrades();
				else if (model is InstitutionModel) owned = OwnedInstitutionGrades();
			}
			// Whether it can be made here is asked of a blueprint, not of a building that stands.
			var goods = owned != null && building == null && model is WorkshopModel workshop ? Producible.With(workshop) : null;
			doc.Heading(GameData.Text("GameUI_BuildingPanel_Recipes"));
			foreach (object recipe in recipes) {
				string name = Recipes.Name(recipe);
				if (string.IsNullOrEmpty(name)) continue;
				if (owned != null) name = Compared(recipe, name, owned);
				if (goods != null && recipe is WorkshopRecipeModel made && !Producible.Can(made, goods))
					name = Loc.T("tooltips.building.cannot_produce", new { recipe = name });
				string from = Recipes.Ingredients(recipe);
				if (from != null) name = Loc.T("tooltips.building.recipe_from", new { recipe = name, goods = from });
				float time = Recipes.Time(recipe, building);
				if (time > 0f) name += ", " + GameData.MinSec(time);
				doc.Line(name, recipe);
			}
		}

		/// <summary>A blueprint for the lists it is picked from. A workshop is its recipes, each against
		/// the best the settlement has: "Barrels, 3 stars, new. Coats, 2 stars, better, you have 1 star,
		/// cannot produce. Rain engine: Clearance Water". Anything else is its card's description, and
		/// for a service building the needs nothing else serves.</summary>
		public static string Blueprint(BuildingModel model) {
			if (model == null) return null;
			string card = model.ListDescription;
			if (!GameData.InSettlement) return Plain(card);
			if (!(model is WorkshopModel workshop)) return Controls.Spoken.Join(Plain(card), NewServices(model as InstitutionModel));
			var owned = OwnedWorkshopGrades();
			var goods = Producible.With(workshop);
			var lines = new List<string>();
			foreach (object recipe in Recipes.Of(model)) {
				var good = Recipes.Product(recipe, out _);
				var grade = Recipes.Grade(recipe);
				if (good == null) continue;
				string name = good.displayName.Text;
				if (grade != null) name = Loc.T("tooltips.recipe.name_grade", new { name, grade = Icons.Stars(grade.level) });
				name = Compared(recipe, name, owned);
				if (recipe is WorkshopRecipeModel made && !Producible.Can(made, goods)) name = Loc.T("tooltips.building.cannot_produce", new { recipe = name });
				lines.Add(name);
			}
			if (lines.Count == 0) return Plain(card);
			// The card ends with its engine's water.
			if (workshop.rainpunk != null) {
				string last = null;
				foreach (string paragraph in TextUtil.Paragraphs(card)) last = TextUtil.StripRichText(paragraph);
				if (last != null && last.Contains(TextUtil.StripRichText(workshop.rainpunk.water.displayName.Text))) lines.Add(last.TrimEnd('.', ' '));
			}
			return string.Join(". ", lines);
		}

		// Sentences, with more after them: without the last full stop.
		private static string Plain(string card) => EffectFacts.OneLine(card)?.TrimEnd().TrimEnd('.');

		private static string NewServices(InstitutionModel model) {
			if (model == null) return null;
			var owned = OwnedInstitutionGrades();
			var names = new List<string>();
			foreach (object recipe in Recipes.Of(model)) {
				var need = Recipes.Need(recipe);
				if (need != null && !owned.ContainsKey(need.Name) && !names.Contains(need.DisplayName)) names.Add(need.DisplayName);
			}
			return names.Count == 0 ? null : Loc.T("tooltips.building.new_products", new { products = string.Join(", ", names) });
		}

		private static string Compared(object recipe, string name, Dictionary<string, int> owned) {
			var grade = Recipes.Grade(recipe);
			string made = Recipes.Product(recipe, out _)?.Name ?? Recipes.Need(recipe)?.Name;
			if (grade == null || made == null) return name;
			if (!owned.TryGetValue(made, out int best))
				return Loc.T("tooltips.building.recipe_new", new { recipe = name });
			if (best < grade.level)
				return Loc.T("tooltips.building.recipe_better", new { recipe = name, best = GameData.Text("GameUI_BuildingSlotTooltip_RecipesHeader"), owned = Icons.Stars(best) });
			if (best > grade.level)
				return Loc.T("tooltips.building.recipe_worse", new { recipe = name, best = GameData.Text("GameUI_BuildingSlotTooltip_RecipesHeader"), owned = Icons.Stars(best) });
			return name;
		}

		// BuildButtonTooltipRecipesPanel's reckoning: the workshops the player has unlocked plus
		// any other standing in the settlement, and the best grade among their recipes for each
		// good. One pass over the game's workshops instead of the game's one pass per recipe.
		private static Dictionary<string, int> OwnedWorkshopGrades() {
			var best = new Dictionary<string, int>();
			var settings = GameData.Settings;
			void Note(WorkshopModel workshop) {
				foreach (string name in GameMB.RecipesService.GetRecipesFor(workshop.Name)) {
					var recipe = settings.GetWorkshopRecipe(name);
					if (recipe.producedGood?.good == null || recipe.grade == null) continue;
					Raise(best, recipe.producedGood.Name, recipe.grade.level);
				}
			}
			foreach (WorkshopModel workshop in settings.workshops)
				if (workshop != null && GameMB.GameContentService.IsUnlocked(workshop)) Note(workshop);
			foreach (Workshop workshop in GameMB.BuildingsService.Workshops.Values)
				if (!GameMB.GameContentService.IsUnlocked(workshop.model)) Note(workshop.model);
			return best;
		}

		// The same for institutions, by served need. The game compares their fixed recipes.
		private static Dictionary<string, int> OwnedInstitutionGrades() {
			var best = new Dictionary<string, int>();
			void Note(InstitutionModel institution) {
				foreach (InstitutionRecipeModel recipe in institution.recipes) {
					if (recipe == null || recipe.servedNeed == null || recipe.grade == null) continue;
					Raise(best, recipe.servedNeed.Name, recipe.grade.level);
				}
			}
			foreach (InstitutionModel institution in GameData.Settings.Institutions)
				if (institution != null && GameMB.GameContentService.IsUnlocked(institution)) Note(institution);
			foreach (Institution institution in GameMB.BuildingsService.Institutions.Values)
				if (!GameMB.GameContentService.IsUnlocked(institution.model)) Note(institution.model);
			return best;
		}

		private static void Raise(Dictionary<string, int> best, string name, int level) {
			if (!best.TryGetValue(name, out int known) || level > known) best[name] = level;
		}

		// A house: its residents out of its places, with the bonuses of this game in a settlement, who lives in it and
		// the needs it serves.
		private static void Housing(BuildingModel model, Building building, DetailsDoc doc) {
			if (!(model is HouseModel house)) return;
			int places = house.housingPlaces;
			if (GameData.InSettlement)
				places = building is House lived
					? GameMB.EffectsService.GetHouseCapacity(lived)
					: GameMB.EffectsService.GetHouseCapacity(house);
			doc.Line(GameData.Text("GameUI_HousePanel_ResidentsCounter", building is House home ? home.state.residents.Count : 0, places));
			doc.List(Loc.T("tooltips.building.species"), house.housingRaces, race => race.displayName.Text);
			doc.List(Loc.T("tooltips.building.needs"), house.servedNeeds, need => need.DisplayName);
		}

		// The effects a building gives while it stands or is staffed, as the encyclopedia lists
		// them for an institution.
		private static void Effects(BuildingModel model, DetailsDoc doc) {
			bool any = model is InstitutionModel serving ? serving.activeEffects?.Length > 0
				: model is DecorationModel adorning && adorning.activeEffects?.Length > 0;
			if (!any) return;
			doc.Heading(GameData.Text("GameUI_DecorationPanel_ActiveEffectsHeader"));
			if (model is InstitutionModel institution && institution.activeEffects != null)
				foreach (InstitutionEffectModel active in institution.activeEffects) {
					if (active == null || active.effect == null) continue;
					doc.Line(Loc.T("tooltips.building.effect_workers", new {
						effect = OrderRenderer.FullLine(active.effect), workers = active.minWorkers }), active.effect);
				}
			if (model is DecorationModel decoration && decoration.activeEffects != null)
				foreach (EffectModel effect in decoration.activeEffects)
					if (effect != null)
						doc.Line(OrderRenderer.FullLine(effect), effect);
		}

		// The upgrade levels with their cost and perks: for a model where the encyclopedia shows
		// them, for a live building where its panel does, with the perks already bought marked.
		private static void Upgrades(BuildingModel model, Building building, DetailsDoc doc) {
			if (!(model is UpgradableBuildingModel upgradable) || upgradable.levels == null) return;
			if (building != null ? !building.HasUpgrades : upgradable.hideUpgradesInWiki) return;
			var upgraded = building as UpgradableBuilding;
			if (upgradable.levels.Length > 1) doc.Heading(GameData.Text("GameUI_UpgradesPanel_Header"));
			// The encyclopedia's help on them: how many may be chosen, and that the choice is final.
			if (upgradable.wikiUpgradesTooltipDesc != null && upgradable.wikiUpgradesTooltipDesc.HasText) doc.Text(upgradable.wikiUpgradesTooltipDesc.Text);
			// Level 0 is the building as built: the game lists from 1.
			for (int level = 1; level < upgradable.levels.Length; level++) {
				var step = upgradable.levels[level];
				if (step == null) continue;

				int before = doc.Lines.Count;
				doc.List(step.requiredGoods, goods => Loc.T("tooltips.building.upgrade_cost", new { level, goods }),
					GoodsSetRenderer.NameOf);
				if (doc.Lines.Count == before) doc.Line(Loc.T("tooltips.building.upgrade", new { level }));

				if (step.options == null) continue;
				for (int option = 0; option < step.options.Length; option++) {
					var perk = step.options[option];
					if (perk == null) continue;
					string name = perk.DisplayName;
					if (upgraded != null && upgraded.IsUpgraded(level, option))
						name = Loc.T("tooltips.building.perk_bought", new { perk = name });
					string description = EffectFacts.Try(() => perk.GetDescription(building));
					// The footnote of the perk's tooltip, joined as the game joins one to a
					// description where it has a single text for both (RewardPickSlot).
					string footnote = EffectFacts.Try(perk.GetTooltipFootnote);
					if (!string.IsNullOrWhiteSpace(TextUtil.StripRichText(footnote)))
						description = string.IsNullOrWhiteSpace(TextUtil.StripRichText(description))
							? footnote
							: description + " (" + footnote + ")";
					if (string.IsNullOrWhiteSpace(TextUtil.StripRichText(description))) doc.Line(name);
					else doc.Fact(name, description);
				}
			}
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	public static partial class DetailsDev {
		/// <summary>The building with this model name ("Lumbermill"), or the first whose name
		/// contains the text, ignoring case.</summary>
		public static BuildingModel Building(string name) {
			var buildings = GameData.Settings.Buildings;
			foreach (var building in buildings)
				if (building.Name == name) return building;
			foreach (var building in buildings)
				if (building.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return building;
			return null;
		}

		/// <summary>The first building standing in the settlement whose model
		/// <see cref="Building"/> finds, or null when none stands.</summary>
		public static Eremite.Buildings.Building LiveBuilding(string name) {
			if (!GameData.InSettlement) return null;
			var model = Building(name);
			if (model == null) return null;
			foreach (var building in GameMB.BuildingsService.Buildings.Values)
				if (building != null && building.BuildingModel == model) return building;
			return null;
		}
	}
}
#endif
