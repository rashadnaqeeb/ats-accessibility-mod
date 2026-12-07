using System.Collections.Generic;
using Eremite.Buildings;
using Eremite.Characters.Villagers;
using Eremite.Model;
using Eremite.Model.Effects;
using Eremite.Model.Effects.Events;
using Eremite.Model.Effects.Payment;
using Eremite.Model.Effects.Recipes;
using Eremite.Model.Meta;
using Eremite.Model.Trade;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// The other things an effect is about, read from the typed fields of the effect classes: the
	/// good a goods effect gives, the building a building effect changes, the recipe, species,
	/// need, trader or relic of the others, and the things the hooks of a hooked effect watch.
	/// Each is the game's own model, so a details line can link to it.
	/// </summary>
	internal static class EffectLinks {
		// How deep nested effects are followed. The game's composites are two or three deep.
		private const int MaxDepth = 4;

		/// <summary>The things the effect and the effects nested in it concern, each once, in the
		/// order the fields name them. The nested effects themselves are not among them: see
		/// <see cref="Nested(EffectModel)"/>.</summary>
		public static List<object> Concerns(EffectModel effect) {
			var things = new List<object>();
			Collect(effect, things, new List<EffectModel>(), 0);
			return things;
		}

		/// <summary>The effects directly inside this one: the rewards of a composite, what a
		/// hooked effect does at once and when its hook fires, the one effect a wrapper carries.</summary>
		public static List<EffectModel> Nested(EffectModel effect) {
			var nested = new List<EffectModel>();
			switch (effect) {
				case CompositeEffectModel composite:
					AddEffects(nested, composite.rewards);
					break;
				case HookedEffectModel hooked:
					AddEffects(nested, hooked.instantEffects);
					AddEffects(nested, hooked.hookedEffects);
					break;
				case AddActiveAbilityEffectModel ability:
					AddEffect(nested, ability.effect);
					break;
				case AdditionalDeathEffectModel death:
					AddEffect(nested, death.effect);
					break;
				case TraderAssaultExtraConsequenceEffectModel assault:
					AddEffect(nested, assault.effect);
					break;
				case PaymentEffectModel payment:
					AddEffect(nested, payment.penalty);
					break;
				case HearthSacrificeRecipeEffectModel sacrifice:
					if (sacrifice.recipe != null) AddEffect(nested, sacrifice.recipe.effect);
					break;
				case RewardsPackEffectModel pack:
					AddDrops(nested, pack.effects);
					break;
				case TradersMerchandiseOfferOverrideEffectModel offer:
					AddDrops(nested, offer.merchandise);
					break;
			}
			return nested;
		}

		/// <summary>The things a building perk concerns: the perks nested in it and the effect or
		/// villager perk it gives.</summary>
		public static List<object> Concerns(BuildingPerkModel perk) {
			var things = new List<object>();
			switch (perk) {
				case CompositeBuildingPerkModel composite:
					if (composite.nestedPerks != null)
						foreach (var nested in composite.nestedPerks) Add(things, nested);
					break;
				case GlobalEffectBuildingPerkModel global:
					Add(things, global.effect);
					break;
				case BackgroundGlobalEffectBuildingPerkModel background:
					Add(things, background.effect);
					break;
				case VillagerPerkBuildingPerkModel villager:
					Add(things, villager.perk);
					break;
				case HousingVillagerPerkBuildingPerkModel housing:
					Add(things, housing.perk);
					break;
				case ReplaceRainpunkEngineEffectPerkModel engine:
					Add(things, engine.perk);
					break;
			}
			return things;
		}

		/// <summary>The things a cycle effect concerns: the settlement effect it carries or the
		/// good it adds to the embark.</summary>
		public static List<object> Concerns(CycleEffectModel effect) {
			var things = new List<object>();
			switch (effect) {
				case AbilityCycleEffectModel ability:
					Add(things, ability.gameEffect);
					break;
				case EmbarkEffectCycleEffectModel embark:
					Add(things, embark.effect);
					break;
				case EmbarkGoodCycleEffectModel good:
					Add(things, good.good);
					break;
			}
			return things;
		}

		private static void Collect(EffectModel effect, List<object> things, List<EffectModel> seen, int depth) {
			if (effect == null || depth > MaxDepth || seen.Contains(effect)) return;
			seen.Add(effect);
			Own(effect, things);
			foreach (var nested in Nested(effect)) Collect(nested, things, seen, depth + 1);
		}

		// One case per effect class that has a field naming another thing. A base class stands for
		// its subclasses; a subclass with more to say comes before its base.
		private static void Own(EffectModel effect, List<object> things) {
			switch (effect) {
				// Goods.
				case GoodsEffectModel e: Add(things, e.good); break;
				case GoodsPerMinEffectModel e: Add(things, e.good); break;
				case GoodsRawProductionEffectModel e: Add(things, e.good); break;
				case PerkCrafterChargeEffectModel e: Add(things, e.good); break;
				case SaveVillagerForGoodsEffectModel e: Add(things, e.price); break;
				case TraderGoodSellPriceEffectModel e: Add(things, e.good); break;
				case RemoveGoodsByCategoryEffectModel e: AddAll(things, e.possibleGoods); break;
				case RemoveGoodsInTimeEffectModel e: AddAll(things, e.possibleGoods); break;
				case RandomGoodsEffectModel e: AddWeighted(things, e.goods); break;
				case RewardsPackEffectModel e: AddWeighted(things, e.goods); break;
				case PaymentEffectModel e: Add(things, e.costPerPayment); break;
				case HearthSacrificeRecipeEffectModel e:
					if (e.recipe != null) Add(things, e.recipe.goodPerMin);
					break;

				// Recipes: the recipe and the building that gets it.
				case RecipeEffectModel e:
					if (e.recipe == null) break;
					Add(things, RecipeOf(e.recipe));
					Add(things, e.recipe.AffectedBuilding);
					break;

				// Buildings.
				case BaseBuildingEffectModel e: Add(things, e.building); break;
				case BuildingPerkEffectModel e: Add(things, e.building); Add(things, e.perk); break;
				case BuildingPerkFromContextEffectModel e: Add(things, e.perk); break;
				case BuildingStorageCapacityEffectModel e: Add(things, e.building); break;
				case CloningEffectModel e: Add(things, e.toSpawn); break;
				case HousesBonusCapacityEffectModel e: Add(things, e.house); break;
				case LockBuildingEffectModel e: Add(things, e.building); break;
				case ReplaceBuildingEffectModel e: Add(things, e.building); break;
				case ReplaceRainpunkEngineEffectModel e: AddAll(things, e.workshops); Add(things, e.perk); break;
				case SpawnBuildingAroundHearth e: AddAll(things, e.toSpawn); break;
				case SpawnBuildingOnEffectModel e: Add(things, e.building); break;
				case SpawnBuildingOnFarmfieldEffectModel e: Add(things, e.toSpawn); break;
				case SpawnBuildingOnDeathEffectModel e: Add(things, e.building); break;
				case RemoveBuildingEffectModel e: AddAll(things, e.possibleBuildings); break;
				case WorkplacePerkEffectModel e: Add(things, e.building); Add(things, e.perk); break;

				// Species.
				case BlockHostilityForRaceEffectModel e: Add(things, e.race); break;
				case BonusRaceReputationTresholdEffectModel e: Add(things, e.race); break;
				case NewcomersRaceBonusEffectModel e: Add(things, e.race); break;
				case NewVillagersEffectModel e: Add(things, e.race); break;
				case RaceResolveEffectEffectModel e: Add(things, e.race); break;
				case VillagersDeathEffectModel e: Add(things, e.specificRace); break;

				// Needs and villager perks.
				case NeedPerkEffectModel e: Add(things, e.need); Add(things, e.perk); break;
				case CharmVillagersEffectModel e: Add(things, e.villagerPerk); break;
				case ProfessionPerkEffectModel e: Add(things, e.perk); break;
				case VillagersFoodPerkEffectModel e: Add(things, e.perk); break;
				case VillagersPerkEffectModel e: Add(things, e.perk); break;

				// Traders and relics.
				case ExtraTraderEffectModel e: Add(things, e.trader); break;
				case TraderArrivalEffectModel e: Add(things, e.trader); break;
				case TraderAttackUnlockEffectModel e: Add(things, e.trader); break;
				case RewardChaseEffectModel e: AddAll(things, e.possibleRewards); break;

				// What the hooks of a hooked effect watch.
				case HookedEffectModel e:
					Hooks(e.hooks, things);
					Hooks(e.removalHooks, things);
					break;
			}
		}

		/// <summary>The things a hook watches: the good, need, species or building its condition
		/// names.</summary>
		public static List<object> Concerns(HookLogic hook) {
			var things = new List<object>();
			Hook(hook, things);
			return things;
		}

		private static void Hooks(HookLogic[] hooks, List<object> things) {
			if (hooks == null) return;
			foreach (var hook in hooks) Hook(hook, things);
		}

		private static void Hook(HookLogic hook, List<object> things) {
			switch (hook) {
				case GoodProducedHook h: Add(things, h.good); break;
				case GoodStoredAmountHook h: Add(things, h.good); break;
				case IngredientUsedHook h: Add(things, h.good); break;
				case GoodProducedByListHook h: AddAll(things, h.goods); break;
				case IngredientUsedByListHook h: AddAll(things, h.goods); break;
				case WaterUsedHook h:
					if (h.water != null) Add(things, h.water.good);
					break;
				case NeedFulfilledHook h: Add(things, h.need); break;
				case NeedSatisfiedByListHook h: AddAll(things, h.needs); break;
				case RaceAmountHook h: Add(things, h.race); break;
				case RaceAmountWorkingWithSpecializationHook h: Add(things, h.race); break;
				case ReputationGainedByRaceHook h: Add(things, h.race); break;
				case VillagerDeathByRaceHook h: AddAll(things, h.races); break;
				case UniqueBuildingsOwnedHook h: AddAll(things, h.buildings); break;
				case HouseFullyUpgradedHook h: AddAll(things, h.houses); break;
				case VillagerHousedInUpgradedHouseHook h: Add(things, h.house); break;
				case WorkerInUpgradedBuildingHook h: Add(things, h.building); break;
			}
		}

		// The recipe model inside a recipe reward. Each reward class keeps its own typed field.
		private static RecipeModel RecipeOf(RecipeReward reward) {
			switch (reward) {
				case WorkshopRecipeReward r: return r.recipe;
				case FarmRecipeReward r: return r.recipe;
				case CollectorRecipeReward r: return r.recipe;
				case GathererHutRecipeReward r: return r.recipe;
				case MineRecipeReward r: return r.recipe;
				default: return null;
			}
		}

		/// <summary>The thing's localized name: from its renderer, or for a kind whose renderer
		/// is not there, from the model itself.</summary>
		public static string NameOf(object thing) {
			string name = Details.NameOf(thing);
			if (!string.IsNullOrEmpty(name)) return name;
			switch (thing) {
				case GoodModel good: name = good.displayName.Text; break;
				case BuildingModel building: name = building.displayName.Text; break;
				case RaceModel race: name = race.displayName.Text; break;
				case NeedModel need: name = need.DisplayName; break;
				case TraderModel trader: name = trader.displayName.Text; break;
				case RecipeModel recipe:
					var produced = GameData.Settings?.GetGood(recipe.GetProducedGood());
					name = produced != null ? produced.displayName.Text : null;
					break;
				default: return null;
			}
			name = TextUtil.StripRichText(name);
			return GameData.IsMissing(name) ? null : name;
		}

		// A good is linked by its model, the same object an icon in a description links to, so
		// the two are seen as one.
		private static void Add(List<object> things, GoodRef good) {
			if (good != null) Add(things, good.good);
		}

		private static void AddWeighted(List<object> things, GoodRefWeight[] goods) {
			if (goods == null) return;
			foreach (var good in goods)
				if (good != null) Add(things, good.good);
		}

		private static void AddAll<T>(List<object> things, T[] models) where T : UnityEngine.Object {
			if (models == null) return;
			foreach (var model in models) Add(things, model);
		}

		private static void Add(List<object> things, UnityEngine.Object model) {
			if (model == null || things.Contains(model)) return;
			things.Add(model);
		}

		private static void AddEffects(List<EffectModel> nested, EffectModel[] effects) {
			if (effects == null) return;
			foreach (var effect in effects) AddEffect(nested, effect);
		}

		private static void AddDrops(List<EffectModel> nested, EffectDrop[] drops) {
			if (drops == null) return;
			foreach (var drop in drops)
				if (drop != null) AddEffect(nested, drop.reward);
		}

		private static void AddEffect(List<EffectModel> nested, EffectModel effect) {
			if (effect == null || nested.Contains(effect)) return;
			nested.Add(effect);
		}
	}
}
