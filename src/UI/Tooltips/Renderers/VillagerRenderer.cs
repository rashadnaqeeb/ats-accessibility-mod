using System;
using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Characters.Villagers;
using Eremite.Model;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// A live villager, as the game's VillagerPanel shows one: species, profession, workplace,
	/// what the villager is doing, house, resolve with the counters of the ResolveTooltip, then
	/// the panel's five groups of resolve effects (needs, global, species, other positive, other
	/// negative), each effect with its value, and the perks the panel puts in the last two.
	/// </summary>
	public sealed class VillagerRenderer: DetailsRenderer<Villager> {
		protected override string Name(Villager villager) {
			if (villager.state == null) return null;
			return villager.externalName.IsNone() ? villager.state.name : villager.externalName;
		}

		protected override void Render(Villager villager, DetailsDoc doc) {
			if (!GameData.InSettlement || villager.state == null || villager.raceModel == null) return;
			var state = villager.state;
			var race = villager.raceModel;

			doc.Link(race, race.displayName.Text);
			if (villager.professionModel != null) doc.Line(villager.professionModel.displayName.Text);

			var buildings = GameMB.BuildingsService;
			if (state.workId > 0 && buildings.Buildings.TryGetValue(state.workId, out Building workplace) && workplace != null)
				doc.Fact(GameData.Text("GameUI_VillagerPanel_TargetWorkplaceButton_Tooltip_Header"),
					workplace.DisplayName, Linked(workplace));
			Task(villager, doc);
			if (state.house > 0 && buildings.Houses.TryGetValue(state.house, out House house) && house != null)
				doc.Fact(GameData.Text("GameUI_VillagerPanel_TargetHouseButton_Tooltip_Header"),
					house.DisplayName, Linked(house));
			else
				doc.Line(GameData.Text("GameUI_RaceSlot_HomelessCounterTooltip_Desc"));

			Resolve(villager, doc);
			Needs(villager, doc);
			Effects(villager, doc, "GameUI_VillagerPanel_GlobalEffects", effect => effect.type == ResolveEffectType.Global);
			Effects(villager, doc, "GameUI_VillagerPanel_RacialEffects", effect => effect.type == ResolveEffectType.Race);
			Effects(villager, doc, "GameUI_VillagerPanel_OthersPositive",
				effect => effect.type == ResolveEffectType.Other && effect.resolve > 0, perksPositive: true);
			Effects(villager, doc, "GameUI_VillagerPanel_OthersNegative",
				effect => effect.type == ResolveEffectType.Other && effect.resolve < 0, perksPositive: false);
		}

		// The live building where a renderer reads one, otherwise its model.
		private static object Linked(Building building) =>
			Details.Knows(building) ? (object)building : building.BuildingModel;

		// The panel's status line: what the villager is doing, with the good it shows beside it.
		private static void Task(Villager villager, DetailsDoc doc) {
			string task;
			Good good;
			try {
				task = villager.GetTaskDescription();
				good = villager.GetGoodToShow();
			} catch (InvalidOperationException) {
				// The brain has no task for a moment while its stack is rebuilt.
				return;
			}
			if (good.IsNone()) doc.Line(task);
			else if (string.IsNullOrWhiteSpace(task)) doc.Link(good);
			else doc.Fact(task, Details.NameOf(good), good);
		}

		// The resolve counter and the three sums of its tooltip.
		private static void Resolve(Villager villager, DetailsDoc doc) {
			var rich = MB.RichTextService;
			int initial = villager.raceModel.initialResolve.RoundToIntMath();
			int positive = 0, negative = 0;
			foreach (var effect in villager.state.resolveEffects.Values) {
				if (effect.Resolve > 0) positive += effect.Resolve;
				else negative += effect.Resolve;
			}
			doc.Fact(GameData.Text("GameUI_RaceResolveBarTooltip_MainHeader"),
				rich.GetFormatedCounter(initial + villager.GetResolveImpact(), forceNoPlus: true));
			doc.Fact(GameData.Text("GameUI_RaceResolveTooltip_Base"), rich.GetFormatedCounter(initial, forceNoPlus: true));
			doc.Fact(GameData.Text("GameUI_RaceResolveTooltip_Positive"), rich.GetFormatedCounter(positive));
			doc.Fact(GameData.Text("GameUI_RaceResolveTooltip_Negative"), rich.GetFormatedCounter(negative));
		}

		// One slot per need of the species: the met ones with their value, the rest (grey in the
		// panel) named together.
		private static void Needs(Villager villager, DetailsDoc doc) {
			var needs = villager.raceModel.needs;
			if (needs == null) return;
			bool headed = false;
			var unmet = new List<object>();
			var unmetNames = new List<string>();
			foreach (NeedModel need in needs) {
				if (need == null || !need.isVisible || need.effect == null) continue;
				var effect = need.HasFallbackEffect && villager.IsImpactedBy(need.fallbackEffect)
					? need.fallbackEffect : need.effect;
				if (!villager.IsImpactedBy(effect)) {
					unmet.Add(new DetailLink(effect, effect.displayName.Text));
					unmetNames.Add(effect.displayName.Text);
					continue;
				}
				Head(doc, "GameUI_VillagerPanel_Needs", ref headed);
				EffectLine(villager, effect, doc);
			}
			if (unmet.Count == 0) return;
			Head(doc, "GameUI_VillagerPanel_Needs", ref headed);
			doc.Line(Loc.T("tooltips.villager.needs_unmet", new { needs = string.Join(", ", unmetNames) }), unmet.ToArray());
		}

		// One of the panel's groups of effects on the villager, under the game's own header. The
		// two "other" groups also hold the villager's perks.
		private static void Effects(Villager villager, DetailsDoc doc, string header,
				Func<ResolveEffectModel, bool> belongs, bool? perksPositive = null) {
			bool headed = false;
			var settings = GameData.Settings;
			foreach (string name in villager.state.resolveEffects.Keys) {
				var effect = settings.GetResolveEffect(name);
				if (effect == null || !belongs(effect)) continue;
				Head(doc, header, ref headed);
				EffectLine(villager, effect, doc);
			}
			if (perksPositive == null) return;
			foreach (var perk in Perks(villager, perksPositive.Value)) {
				var model = settings.GetVillagerPerk(perk.Key);
				// The panel shows a perk that only carries a resolve effect as that effect.
				if (model == null || model.isPositive != perksPositive.Value || model is VillagerResolveEffectPerkModel) continue;
				Head(doc, header, ref headed);
				string perkName = model.displayName.Text;
				doc.Line(perk.Value > 1 ? Loc.T("tooltips.amount_of", new { amount = perk.Value, name = perkName }) : perkName, model);
			}
		}

		private static void Head(DetailsDoc doc, string header, ref bool headed) {
			if (headed) return;
			headed = true;
			doc.Heading(GameData.Text(header));
		}

		private static void EffectLine(Villager villager, ResolveEffectModel effect, DetailsDoc doc) =>
			doc.Fact(effect.displayName.Text, MB.RichTextService.GetFormatedCounter(villager.GetResolveImpact(effect)), effect);

		// The perks the panel lists, in its order, each with its count (0 where the game keeps
		// none). The positive list alone includes the perks of the villager's house.
		private static IEnumerable<KeyValuePair<string, int>> Perks(Villager villager, bool positive) {
			var perks = villager.state.perks;
			foreach (string perk in perks.workplacePerks) yield return new KeyValuePair<string, int>(perk, 0);
			foreach (string perk in perks.weatherPerks) yield return new KeyValuePair<string, int>(perk, 0);
			foreach (var perk in perks.needsPerks) yield return perk;
			if (positive && villager.state.house > 0
					&& GameMB.BuildingsService.Houses.TryGetValue(villager.state.house, out House house) && house != null)
				foreach (string perk in house.state.housingPerks) yield return new KeyValuePair<string, int>(perk, 0);
			foreach (var perk in perks.otherPerks)
				if (perk.Value > 0) yield return perk;
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	public static partial class DetailsDev {
		/// <summary>The villager at this place in the settlement's list, or null.</summary>
		public static Eremite.Characters.Villagers.Villager Villager(int index) {
			if (!GameData.InSettlement) return null;
			foreach (var villager in Eremite.GameMB.VillagersService.Villagers.Values)
				if (index-- == 0) return villager;
			return null;
		}

		/// <summary>The first living villager who has a workplace, or the first who has none.</summary>
		public static Eremite.Characters.Villagers.Villager VillagerWithJob(bool employed) {
			if (!GameData.InSettlement) return null;
			foreach (var villager in Eremite.GameMB.VillagersService.Villagers.Values)
				if (villager != null && villager.state.isAlive && villager.state.workId > 0 == employed) return villager;
			return null;
		}

		/// <summary>The villager perk with this model name, or the first whose name contains
		/// the text, ignoring case.</summary>
		public static Eremite.Characters.Villagers.VillagerPerkModel VillagerPerk(string name) {
			var perks = GameData.Settings.villagersPerks;
			foreach (var perk in perks)
				if (perk.Name == name) return perk;
			foreach (var perk in perks)
				if (perk.Name.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0) return perk;
			return null;
		}
	}
}
#endif
