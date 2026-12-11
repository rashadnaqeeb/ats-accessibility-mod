using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Controller;
using Eremite.Model;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// A species, from a <see cref="RaceModel"/>. The description, then for a species living in
	/// this settlement what the game's HUD shows of it: the RaceSlotTooltip's counts; under
	/// "Resolve" the RaceResolveBarTooltip's numbers with the RaceTargetResolveTooltip's sums;
	/// the needs as the species panel draws them; then, as its "Other Positive" and "Other
	/// Negative" slots group them, every other resolve effect acting on the species, the largest
	/// first. Then the abilities and specializations, and the encyclopedia's attributes and
	/// buildings, each under its heading.
	/// </summary>
	public sealed class SpeciesRenderer: DetailsRenderer<RaceModel> {
		// Labels the game keeps in its tooltip and encyclopedia prefabs.
		private const string PopulationKey = "GameUI_RaceSlotTooltip_Population";
		private const string FreeWorkersKey = "GameUI_RaceSlotTooltip_FreeWorkers";
		private const string HomelessKey = "GameUI_RaceSlot_HomelessCounterTooltip_Desc";
		private const string PassiveKey = "GameUI_RaceSlotTooltip_PassiveAbility";
		private const string RevealKey = "Label_MetaReward_RevealEffect";
		private const string CurrentResolveKey = "GameUI_RaceResolveBarTooltip_CurrentResolve";
		private const string TargetResolveKey = "GameUI_RaceResolveBarTooltip_TargetResolve";
		private const string ThresholdKey = "GameUI_RaceResolveBarTooltip_ReputationThreshold";
		private const string GainedKey = "GameUI_RaceResolveBarTooltip_GainedReputation";
		private const string ResolveHeaderKey = "GameUI_RaceResolveBarTooltip_MainHeader";
		private const string BaseResolveKey = "GameUI_RaceResolveTooltip_Base";
		private const string PositiveKey = "GameUI_RaceResolveTooltip_Positive";
		private const string NegativeKey = "GameUI_RaceResolveTooltip_Negative";
		private const string BreakIntervalKey = "GameUI_WikiPopup_Races_TooltipBreakTime_Header";
		private const string ResilienceKey = "GameUI_VillagerPanel_Resilience";
		private const string DemandingKey = "GameUI_VillagerPanel_Demanding";
		private const string DecadentKey = "GameUI_VillagerPanel_Decadent";
		private const string HungerToleranceKey = "GameUI_WikiPopup_Races_HungerStacksToDie";
		private const string NeedsKey = "GameUI_VillagerPanel_Needs";
		private const string BuildingsKey = "MenuUI_Wiki_Races_BuildingsHeader";
		private const string AttributesKey = "GameUI_VillagerPanel_Stats";
		private const string OthersPositiveKey = "GameUI_VillagerPanel_OthersPositive";
		private const string OthersNegativeKey = "GameUI_VillagerPanel_OthersNegative";

		// The plural, as the game's own species tooltip and panel are titled.
		protected override string Name(RaceModel race) => race.pluralName.Text;

		protected override void Render(RaceModel race, DetailsDoc doc) {
			// The encyclopedia's description: the fuller of the game's two.
			doc.Text(race.description.Text);

			bool present = SpeciesText.Present(race);
			if (present) {
				RenderLive(race, doc);
				RenderResolve(race, doc);
			}
			RenderNeeds(race, doc, present);
			if (present) {
				RenderOthers(race, doc, positive: true);
				RenderOthers(race, doc, positive: false);
			}
			doc.EndSection();
			RenderAbilities(race, doc);
			RenderSpecializations(race, doc);

			doc.Heading(SpeciesText.Label(AttributesKey));
			// The base is in the resolve sums above when those are shown.
			if (!present)
				Attribute(doc, BaseResolveKey, race.initialResolve.ToString(), "BaseResolve");
			Attribute(doc, BreakIntervalKey, GameData.MinSec(race.needsInterval), "BreakTime");
			Attribute(doc, ResilienceKey, SpeciesText.Of(race.resilienceLabel), "Resilient");
			Attribute(doc, DemandingKey, race.resolveForReputationTreshold.x.ToString(), "Demanding");
			Attribute(doc, DecadentKey, race.reputationTresholdIncreasePerReputation.RoundToInt().ToString(), "Decadent");
			Attribute(doc, HungerToleranceKey, race.hungerTolerance.ToString(), "HungerStacksToDie");

			if (race.racialBuildings != null && race.racialBuildings.Length > 0) {
				doc.Heading(SpeciesText.Label(BuildingsKey));
				foreach (BuildingModel building in race.racialBuildings) doc.Link(building);
			}
		}

		// In a settlement the needs the game's own species panel shows; outside one every need, as
		// the encyclopedia lists them.
		private static void RenderNeeds(RaceModel race, DetailsDoc doc, bool present) {
			if (race.needs == null) return;
			bool any = false;
			bool settled = GameData.InSettlement;
			foreach (NeedModel need in race.needs) {
				if (need == null || (settled && !need.isVisible)) continue;
				if (!any) doc.Heading(SpeciesText.Label(NeedsKey));
				any = true;
				if (!present) doc.Link(need);
				else doc.Link(new RaceNeed(race, need), NeedLine(race, need));
			}
		}

		// An attribute of the encyclopedia's page; its line opens the game's explanation of it.
		private static void Attribute(DetailsDoc doc, string key, string value, string help) {
			string label = SpeciesText.Label(key);
			doc.Fact(label, value, new PlainDetails(label, GameData.Text("GameUI_WikiPopup_Races_Tooltip" + help + "_Desc")));
		}

		// What the species panel draws on a need's icon: the resolve it gives now out of the most it
		// could give, and how much there is of what meets it.
		internal static string NeedLine(RaceModel race, NeedModel need) {
			string line = Loc.T("tooltips.species.need_met", new {
				need = need.DisplayName,
				count = GameMB.NeedsService.CountVillagersWithFulfilled(need, race),
				population = GameMB.VillagersService.GetRaceAmount(race.Name) });
			line = Loc.T("tooltips.species.need_impact", new { need = line, impact = SpeciesText.Signed(Impact(race, need)),
				max = GameMB.NeedsService.GetMaxResolveImpact(race, need) }); // a ceiling, not a change: no plus
			return need.presentation == null ? line
				: Loc.T("tooltips.species.need_available", new { need = line, amount = need.presentation.GetAmountFor(race) });
		}

		/// <summary>The resolve a need gives the species now, on average, as the species panel
		/// writes it on the need's icon.</summary>
		public static int Impact(RaceModel race, NeedModel need) {
			var resolve = GameMB.ResolveService;
			return need.fallbackEffect != null
				? resolve.GetRoundedAverageResolveImpact(race.Name, need.effect, need.fallbackEffect)
				: resolve.GetRoundedAverageResolveImpact(race.Name, need.effect);
		}

		// What the HUD's species tooltip shows.
		private static void RenderLive(RaceModel race, DetailsDoc doc) {
			string name = race.Name;
			var villagers = GameMB.VillagersService;
			var resolve = GameMB.ResolveService;

			int population = villagers.GetRaceAmount(name);
			doc.Fact(SpeciesText.Label(PopulationKey), population.ToString());
			doc.Fact(SpeciesText.Label(FreeWorkersKey), villagers.GetDefaultProfessionAmount(name).ToString());
			doc.Fact(SpeciesText.Label(HomelessKey), villagers.GetHomelessAmount(name).ToString());
			if (!race.canBeFavored)
				doc.Line(GameData.Text(Texts.UI.FavoringButtonTexts.TooltipCantBeFavored_Desc));
			else if (resolve.IsFavored(name))
				doc.Line(Loc.T("tooltips.species.favored"));
		}

		// What the game's resolve bar tooltip shows.
		private static void RenderResolve(RaceModel race, DetailsDoc doc) {
			string name = race.Name;
			var resolve = GameMB.ResolveService;
			int population = GameMB.VillagersService.GetRaceAmount(name);
			doc.Heading(SpeciesText.Label(ResolveHeaderKey));

			// The resolve bar's own sentence: leaving, giving reputation or neither.
			bool leaving = resolve.IsRaceLeaving(name);
			bool source = resolve.IsRaceReputationSource(name);
			string plural = race.pluralName.Text;
			if (leaving) {
				doc.Line(GameData.Text(Texts.UI.RaceResolveBar.Tooltip_Header_Leaving, plural));
				if (population > 0)
					doc.Line(GameData.Text(Texts.UI.RaceResolveBar.Tooltip_Desc_Leaving,
						resolve.GetLeavingTimeLeft(name).CeilToInt(), race.displayName.Text));
			} else if (source) {
				doc.Line(GameData.Text(Texts.UI.RaceResolveBar.Tooltip_Header_Reputation, plural));
				if (population > 0)
					doc.Line(GameData.Text(Texts.UI.RaceResolveBar.Tooltip_Desc_Reputation,
						(resolve.GetDisplayableReputationChange(name) * 60f).ToString("0.00")));
			} else {
				doc.Line(GameData.Text(Texts.UI.RaceResolveBar.Tooltip_Header_Neutral, plural));
				doc.Line(GameData.Text("GameUI_RaceResolveBarTooltip_Description_Neutral"));
			}

			// The bar's leaving icon also comes early, while resolve is still on its way down.
			if (!leaving && SpeciesText.WillLeave(race.Name)) doc.Line(Loc.T("settlement.species.will_leave"));
			doc.Fact(SpeciesText.Label(CurrentResolveKey), resolve.GetRoundedResolveFor(name).ToString());
			doc.Fact(SpeciesText.Label(TargetResolveKey), resolve.GetTargetResolveFor(name).ToString());
			// What the target resolve tooltip sums it from.
			doc.Fact(SpeciesText.Label(BaseResolveKey), race.initialResolve.ToString());
			doc.Fact(SpeciesText.Label(PositiveKey),
				SpeciesText.Signed(resolve.GetRawResolveChangeFor(name, positive: true).RoundToIntMath()));
			doc.Fact(SpeciesText.Label(NegativeKey),
				SpeciesText.Signed(resolve.GetRawResolveChangeFor(name, positive: false).RoundToIntMath()));
			// The game writes a dash while resolve gives no reputation.
			doc.Fact(SpeciesText.Label(ThresholdKey), GameMB.EffectsService.IsReputationFromResolveBlocked()
				? GameData.Text(Texts.NA)
				: resolve.GetMinResolveForReputation(name).ToString());
			doc.Fact(SpeciesText.Label(GainedKey), resolve.GetReputationGainFor(name).RoundTo(1).ToString());
		}

		// The starting ability, which the encyclopedia describes whether or not the player has
		// unlocked it in the citadel, and the passive one.
		private static void RenderAbilities(RaceModel race, DetailsDoc doc) {
			if (race.revealEffect != null) {
				string label = SpeciesText.Label(RevealKey);
				if (!RevealUnlocked(race))
					label = Loc.T("tooltips.species.ability_locked", new { ability = label, locked = GameData.Text(Texts.Locked) });
				doc.Fact(label,
					SpeciesText.Of(race.revealEffectLongDesc) ?? race.revealEffect.DisplayName, race.revealEffect);
			}
			doc.Fact(SpeciesText.Label(PassiveKey),
				SpeciesText.Of(race.passiveEffectLongDesc) ?? SpeciesText.Of(race.passiveEffectDesc), race.passiveEffect);
		}

		// The player's citadel progress, which exists once a profile is loaded.
		private static bool RevealUnlocked(RaceModel race) {
			var meta = MetaController.Instance;
			var perks = meta?.MetaServices?.MetaStateService?.Perks;
			return perks != null && meta.MetaServices.MetaPerksService.IsRevealEffectUnlocked(race.Name);
		}

		// One line per specialization, as the encyclopedia's tooltip lists them.
		private static void RenderSpecializations(RaceModel race, DetailsDoc doc) {
			if (race.characteristics == null) return;
			string label = SpeciesText.Label(Texts.UI.BuildingPanelTexts.SpecializationPrefix);
			foreach (RaceCharacteristicModel characteristic in race.characteristics) {
				var tag = characteristic?.tag;
				if (tag == null || !tag.ShouldBeShown()) continue;
				doc.Fact(label, SpeciesText.Of(tag.longTooltip) ?? SpeciesText.Of(tag.displayName),
					characteristic.buildingPerk, characteristic.globalEffect, characteristic.effect);
			}
		}

		// The resolve effects that are not needs, positive or negative, as the species panel's
		// "Other" slots group them, each effect the largest first. Their combined impact is left
		// out: read on the heading it ran into the first effect's. Nothing when there are none.
		private static void RenderOthers(RaceModel race, DetailsDoc doc, bool positive) {
			string name = race.Name;
			var resolve = GameMB.ResolveService;
			if (!resolve.Effects.TryGetValue(name, out Dictionary<ResolveEffectModel, int> effects)) return;
			var shown = new List<KeyValuePair<ResolveEffectModel, int>>();
			foreach (KeyValuePair<ResolveEffectModel, int> entry in effects)
				if (entry.Key != null && resolve.ShouldDisplayAsOther(entry.Key, entry.Value, positive)) shown.Add(entry);
			if (shown.Count == 0) return;

			var impacts = new Dictionary<ResolveEffectModel, int>();
			foreach (var entry in shown) impacts[entry.Key] = resolve.GetRoundedAverageResolveImpact(name, entry.Key);
			shown.Sort((a, b) => System.Math.Abs(impacts[b.Key]).CompareTo(System.Math.Abs(impacts[a.Key])));

			doc.Heading(SpeciesText.Label(positive ? OthersPositiveKey : OthersNegativeKey));
			int population = GameMB.VillagersService.GetRaceAmount(name);
			foreach (var entry in shown)
				doc.Line(Loc.T("tooltips.species.effect", new {
					effect = entry.Key.displayName.Text,
					impact = SpeciesText.Signed(impacts[entry.Key]),
					affected = entry.Value,
					population,
				}), new RaceResolveEffect(race, entry.Key));
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	// Finders for the dev server's eval, which sees only public members.
	public static partial class DetailsDev {
		/// <summary>The species with this model name ("Beaver", "Foxes"), or the first whose
		/// model name or shown name contains the text, ignoring case.</summary>
		public static RaceModel Race(string name) {
			var races = GameData.Settings.Races;
			foreach (var race in races)
				if (race.Name == name) return race;
			foreach (var race in races)
				if (race.Name.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0) return race;
			foreach (var race in races)
				if ((race.pluralName.Text ?? "").IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0) return race;
			return null;
		}
	}
}
#endif
