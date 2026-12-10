using System;
using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Buildings;
using Eremite.Characters.Automatons;
using Eremite.Characters.Npcs;
using Eremite.Characters.Villagers;
using Eremite.MapObjects;
using Eremite.MenuGenerator;
using Eremite.Model;
using Eremite.Model.Configs;
using Eremite.Model.Effects;
using Eremite.Model.Meta;
using Eremite.Model.State;
using Eremite.Model.Trade;
using Eremite.Narration.UI;
using Eremite.WorldMap;
using Eremite.WorldMap.Model;
using UnityEngine;
using UnityEngine.UI;

namespace ATSAccessibility.Looks {
	/// <summary>
	/// What F2 says: how a thing looks at this moment. A thing is the game's own object, as for the
	/// details (<see cref="Details"/>): something standing on the map, read with its state, or a
	/// model, described as it looks when newly made.
	/// </summary>
	public static class Look {
		/// <summary>Say how the first of these that has a description looks, or that none has.</summary>
		public static void Say(IEnumerable<object> things) {
			string said = null;
			foreach (object thing in things)
				if ((said = Of(thing)) != null) break;
			Tts.Speak(said ?? Loc.T("common.look.none"), interrupt: true);
		}

		/// <summary>How a thing looks now. Null when there is no description of it.</summary>
		public static string Of(object thing) {
			if (!Details.Present(thing)) return null;
			try {
				return Describe(thing);
			} catch (Exception e) {
				Main.Log?.Error("[looks] " + thing.GetType().Name + " threw: " + e);
				return null;
			}
		}

		private static string Describe(object thing) {
			switch (thing) {
				case Building building: return OfBuilding(building);
				case BuildingModel model: return ModelLook(model)?.Say();
				case RelicAtDifficulty relic: return Describe(relic.Relic);

				// The map's own object carries the name of the variant that was placed.
				case NaturalResource tree: return OfObject(tree.Model.Name, tree);
				case ResourceDeposit deposit: return OfObject(deposit.Model.Name, deposit);
				case Lake lake: return OfObject(lake.Model.Name, lake);
				case Ore ore: return OfObject(ore.Model.Name, ore);
				case Spring spring: return OfObject(spring.Model.Name, spring);
				case NaturalResourceModel model: return LookBook.GetObject(model.Name)?.Say();
				case ResourceModel model: return LookBook.GetObject(model.Name)?.Say();
				case OreModel model: return LookBook.GetObject(model.Name)?.Say();
				case SpringModel model: return LookBook.GetObject(model.Name)?.Say();
				case GladeState glade: return glade.wasDiscovered ? null : OfFog(glade);
				case Eremite.View.Field _: return GameData.InSettlement ? Of(GameMB.Biome) : null;

				case Villager villager: return Said("villagers/" + villager.raceModel.Name + (villager.state.isMale ? " male" : " female"));
				case Automaton automaton: return Said("creatures/" + automaton.model.Name);
				case GameNpc npc: return Said("creatures/" + npc.model.Name);
				case RaceModel race: return Said("portraits/" + race.Name);
				case NewcomersGroup group: return Join(group.races.Keys.Select(race => Said("portraits/" + race + " widePortrait")));
				case TraderModel trader: return Said("traders/" + trader.Name);
				case TraderVisitState visit: return Said("traders/" + visit.trader);

				case GoodModel good: return Said("goods/" + good.Name);
				case Good good: return Said("goods/" + good.name);
				case GoodRef good: return Of(good.good);
				case RecipeDetails recipe: return Of(recipe.Recipe);
				case RecipeModel _:
				case HearthNeedRecipeModel _: return Of(Recipes.Product(thing, out _));
				case NeedModel need: return Of(need.referenceGood);
				case RaceNeed need: return Of(need.Need);

				case EffectModel effect: return OfEffect(effect);
				case PerkState perk: return Of(GameData.Effect(perk.name));
				case PerkDetails perk: return Of(perk.Effect);
				case ISeasonalEffectModel _:
				case SeasonalEffectState _:
				case SeasonalEffect _: return OfIcon(SeasonalEffectRenderer.Model(thing)?.Icon);
				case BuildingMetaRewardModel reward: return Of(reward.building);
				case EssentialBuildingMetaRewardModel reward: return Of(reward.building);
				case RaceMetaRewardModel reward: return Of(reward.race);
				case TraderMetaRewardModel reward: return Of(reward.trader);
				case EffectMetaRewardModel reward: return Of(reward.effect);

				case BiomeModel biome: return OfBiome(biome);
				case WorldField field: return OfField(field);
				case ModifierModel modifier: return Said("modifiers/" + modifier.Name);
				case WorldEventModel happening: return Said("worldevents/" + happening.Name);
				case WorldSealModel seal: return Said("seals/" + seal.Name);
				case TradeTownState town: return Said("factions/" + town.faction);

				case CapitalStructureModel structure: return OfStructure(structure);
				case CapitalHomeDecorationModel decoration: return Said("home/" + decoration.Name);
				case MenuSkin background: return Said("menuskins/" + background.Name);
				case MenuSkinMetaRewardModel reward: return Of(reward.menuSkin);
				case CapitalHomeDecorationMetaRewardModel reward: return Of(reward.decoration);
				case EmbarkGoodMetaRewardModel reward: return Of(reward.good);
				case CaravanGoodMetaRewardModel reward: return Of(reward.good);
				case EmbarkEffectMetaRewardModel reward: return Of(reward.effect);
				// The citadel's currencies are described with the goods, as "_Meta" and their name.
				case CurrencyMetaRewardModel reward: return reward.currency?.currency != null ? Said("goods/_Meta " + reward.currency.currency.Name) : null;
				case MetaCurrencyModel currency: return Said("goods/_Meta " + currency.Name);
				case MenuMapGenerator menu: return Of(menu.skin);
				case LookKey key: return key.Key == WholeCityKey ? WholeCity() : Said(key.Key);
				case NPCPanel speaker: return OfSpeaker(speaker);
				case Image picture: return OfSeal(picture.sprite);
				// A window: the figure drawn beside its text.
				case Component view: return OfWindow(view);
				default: return null;
			}
		}

		// The picture on a cornerstone, perk or forest mystery, by the name of its sprite.
		private static string OfIcon(Sprite icon) => icon != null ? Said("icons/" + icon.name) : null;

		// An effect whose picture is not described, but gives a thing, looks as the thing does.
		private static string OfEffect(EffectModel effect) {
			string picture = OfIcon(effect.GetIcon());
			if (picture != null) return picture;
			switch (effect) {
				case GoodsEffectModel goods: return Of(goods.good);
				case BuildingEffectModel building: return Of(building.building);
				case ReplaceBuildingEffectModel building: return Of(building.building);
				case NewVillagersEffectModel villagers: return Of(villagers.race);
				default: return null;
			}
		}

		private static string Said(string key) => LookBook.Get(key)?.Say();

		private static string Join(IEnumerable<string> looks) {
			string said = string.Join(" ", looks.Where(look => look != null));
			return said.Length == 0 ? null : said;
		}

		private static string YesNo(bool yes) => yes ? "yes" : "no";

		// ---- the settlement ----

		// Glade events, ghosts and ruins are one kind of model, and so are buildings and decorations.
		private static readonly string[] BuildingKinds = { "buildings/", "decorations/", "events/", "ghosts/", "ruins/" };

		private static LookText ModelLook(BuildingModel model) {
			foreach (string kind in BuildingKinds) {
				var look = LookBook.Get(kind + model.Name);
				if (look != null) return look;
			}
			return null;
		}

		private static string OfBuilding(Building building) {
			var look = ModelLook(building.BuildingModel);
			if (!building.BuildingState.finished) {
				float progress = building.BuildingState.buildingProgress;
				string site = LookBook.Get("shared/construction")?.Say(state => progress < 0.3f ? "early" : progress < 0.8f ? "middle" : "late");
				return progress < 0.8f || look == null ? site : Join(new[] { look.Say(), site });
			}
			string now = look?.Say(state => StateOf(building, look, state));
			int cysts = building.HasBlight() ? building.GetBuildingBlight().GetActiveCysts() : 0;
			if (now == null || cysts == 0) return now;
			return Join(new[] { now, LookBook.Get("shared/cysts")?.Say(state =>
				state == "cysts" ? cysts == 1 ? "one" : "many" : YesNo(Storm)) });
		}

		// An unopened glade under its mist, with the game's danger marker over it where it shows one.
		private static string OfFog(GladeState glade) => LookBook.Get("shared/fog")?.Say(state =>
			state == "biome" ? BiomeName(GameMB.Biome) ?? "other"
			: state == "season" ? GameMB.CalendarService.Season.ToString()
			: !GameMB.EffectsService.DangerousGladeInfo.Value ? null
			: state == "info" ? YesNo(GameMB.EffectsService.GladeInfo.Value)
			: state != "marker" ? null
			: glade.dangerLevel >= DangerLevel.Forbidden ? "forbidden"
			: glade.dangerLevel >= DangerLevel.Dangerous ? "dangerous" : "none");

		private static bool Storm => GameMB.CalendarService.Season == Season.Storm;

		// A state as the game's view of the building shows it. Null: the state's first value.
		private static string StateOf(Building building, LookText look, string state) {
			switch (state) {
				case "storm": return YesNo(Storm);
				case "working":
					if (!(building is Relic)) return YesNo(Animated(building, "Production"));
					// A creature that moves one of several ways while it is worked on.
					return look.States[state].Skip(1).FirstOrDefault(way => Animated(building, way == "yes" ? "Working" : way));
				case "livedin": return building is House house ? YesNo(house.state.residents.Count > 0) : null;
				case "level": return (building.BuildingState as UpgradableBuildingState)?.level.ToString();
				case "choice":
					var upgrades = (building.BuildingState as UpgradableBuildingState)?.upgrades;
					int chosen = upgrades != null && upgrades.Length > 2 ? Array.IndexOf(upgrades[2], true) : -1;
					return chosen < 0 ? null : chosen.ToString();
			}
			if (building is Hearth hearth) {
				switch (state) {
					case "hub": return (hearth.state.hubIndex + 1).ToString();
					case "sacrifice": return YesNo(hearth.IsAnySacrificeEffectEnabled());
					case "fire":
						if (hearth.state.burningTimeLeft <= 0f) return "out";
						return hearth.state.corruption > 0f && GameMB.BlightService.GetGlobalActiveCysts() > 0 && look.States[state].Contains("corrupted")
							? "corrupted" : "lit";
				}
			}
			if (building is Farmfield field) {
				switch (state) {
					case "plowed": return YesNo(field.state.isPlowed);
					case "crop": return !field.IsSeeded() ? "none" : GameMB.CalendarService.Season == Season.Clearance ? "ready" : "planted";
					case "plant": return field.IsSeeded() ? field.GetRecipe().plant.name : null;
				}
			}
			return state == "water" && building is Extractor pump ? pump.GetWaterType().Name : null;
		}

		private static bool Animated(Building building, string flag) {
			foreach (var animator in building.GetComponentsInChildren<Animator>())
				if (animator.runtimeAnimatorController != null)
					foreach (var parameter in animator.parameters)
						if (parameter.name == flag && parameter.type == AnimatorControllerParameterType.Bool && animator.GetBool(flag)) return true;
			return false;
		}

		private static string OfObject(string model, Component standing) =>
			LookBook.GetObject(model, standing.name.Replace("(Clone)", "").Trim())?.Say();

		// The season shows only where the player is.
		private static string OfBiome(BiomeModel biome) =>
			BiomeLook(biome)?.Say(state =>
				state == "season" && GameData.InSettlement && GameMB.Biome == biome ? GameMB.CalendarService.Season.ToString() : null);

		private static LookText BiomeLook(BiomeModel biome) {
			string name = BiomeName(biome);
			return name == null ? null : LookBook.Get("biomes/" + name);
		}

		// The name a biome is described under. The tutorials' maps are biomes of their own, drawn
		// with the graphics of the Royal Woodlands. Null for one with no description.
		private static string BiomeName(BiomeModel biome) {
			if (biome == null) return null;
			if (LookBook.Get("biomes/" + biome.Name) != null) return biome.Name;
			return GameData.Settings.biomes
				.Where(other => other.graphics?.AssetGUID == biome.graphics?.AssetGUID)
				.Select(other => other.Name).FirstOrDefault(name => LookBook.Get("biomes/" + name) != null);
		}

		// ---- the world map and the Smoldering City ----

		// The storm clouds over a hex not yet explored, with the question mark of what they hide.
		// What stands on the hex, then the land.
		private static string OfField(WorldField field) => Join(new[] { WorldFog(field) }.Concat(WorldFieldRenderer.Seen(field).Select(seen => {
			switch (seen) {
				// Under the fog only the part of a seal above the clouds shows.
				case WorldSealModel seal: return LookBook.Get("worldseals/" + seal.Name)?.Say(state =>
					state == "fog" ? YesNo(!WorldMB.WorldMapService.IsRevealed(field.CubicPos, 1)) : null);
				// The veins around a seal glow red, and lavender on a hex that can be embarked on.
				case BiomeModel biome: return LookBook.Get("hexes/" + biome.Name)?.Say(state =>
					state == "veins" && !MB.WorldStateService.HasSeal(field.CubicPos)
						? WorldMB.WorldMapService.CanBePicked(field.CubicPos) ? "lavender" : "red" : null);
				default: return Of(seen);
			}
		})));

		private static string WorldFog(WorldField field) {
			var pos = field.CubicPos;
			if (WorldMB.WorldMapService.IsRevealed(pos, 1)) return null;
			var world = MB.WorldStateService;
			bool hidden = !world.HasSeal(pos) && (world.HasModifier(pos) || world.HasEvent(pos));
			return LookBook.Get("shared/worldfog")?.Say(state => state == "marker" ? hidden ? "object" : "none" : null);
		}

		// The game's name of a structure, and of its part of the painted city.
		private static readonly Dictionary<string, string> City = new Dictionary<string, string> {
			{ "0_Square", "Market" }, { "1_Forge", "BrassForge" }, { "2_Pionieer", "PioneersGate" }, { "3_Archives", "Obsidian Archives" },
			{ "4_Temple", "Cathedral" }, { "5_FirstDawn", "First Dawn Headquaters" }, { "6_ResearchTower", "Vanguard Spire" },
		};

		private const string WholeCityKey = "city/whole view";

		// The painted valley shows nothing built: then the first sentence of each part that is, which
		// says where it stands (built structures in the game's order, then the home once unlocked).
		private static string WholeCity() {
			var parts = new List<string> { Said(WholeCityKey) };
			var built = new List<string>();
			foreach (var structure in MB.Settings.capitalStructures)
				if (structure != null && WorldMB.CapitalService.GetStructureLevel(structure) > 0 && City.TryGetValue(structure.Name, out string part))
					built.Add(structure.Name);
			built.Sort(string.CompareOrdinal);
			foreach (string name in built) parts.Add(FirstSentence("city/" + City[name]));
			if (MB.MetaPerksService.IsHomeEnbabled()) parts.Add(FirstSentence("city/Home"));
			return Join(parts);
		}

		private static string FirstSentence(string key) {
			var look = LookBook.Get(key);
			return look == null || look.Slots.Count == 0 || look.Slots[0].Count == 0 ? null : look.Slots[0][0].Value;
		}

		// One that is not built yet is only its icon.
		private static string OfStructure(CapitalStructureModel structure) =>
			WorldMB.CapitalService.GetStructureLevel(structure) > 0 && City.TryGetValue(structure.Name, out string part)
				? Said("city/" + part)
				: Said("citybuildings/" + structure.Name);

		// Who speaks, then the face she makes now. Between scenes she is not there.
		private static string OfSpeaker(NPCPanel panel) {
			var poses = panel.GetComponentsInChildren<BodyPose>();
			return poses.Length == 0 ? null : Join(new[] { Said("homecharacter/body") }.Concat(poses.Select(pose => Said("homecharacter/" + pose.name))));
		}

		private static string OfSeal(Sprite icon) {
			if (icon == null) return null;
			foreach (var seal in GameData.Settings.worldSeals)
				if (seal.icon == icon) return Of(seal);
			return null;
		}

		private static string OfWindow(Component view) {
			foreach (var picture in view.GetComponentsInChildren<Image>())
				if (picture.sprite != null && picture.sprite.name.Contains("Portrait")) {
					string said = Said("portraits/" + picture.sprite.name);
					if (said != null) return said;
				}
			return null;
		}
	}

	/// <summary>A picture that is no object of the game's, by its key in the book.</summary>
	public sealed class LookKey {
		public readonly string Key;
		public LookKey(string key) { Key = key; }
	}
}
