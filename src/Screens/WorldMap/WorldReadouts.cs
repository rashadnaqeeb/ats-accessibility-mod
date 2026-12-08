using System.Collections.Generic;
using ATSAccessibility.Map;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Model;
using Eremite.WorldMap.UI;
using UnityEngine;

namespace ATSAccessibility.Screens.WorldMap {
	/// <summary>
	/// The world map's numbers as spoken lines: the cycle, the citadel level, the citadel
	/// resources, the seals, and whether the cursor's hex can be embarked on. The HUD stops and
	/// the one-key readouts both speak these, so a number has one wording wherever it is heard.
	/// Every value is read from the game when the line is asked for.
	/// </summary>
	internal static class WorldReadouts {
		// ---- the cycle ----

		/// <summary>"Year 2, 3 years left in cycle, 1 of 2 games won". When the years are used
		/// up it is the blightstorm and the games. The game counts years from 0 and never shows
		/// the number; the first year is spoken as year 1. Each part is a phrase of its own, so a
		/// part with nothing to say is left out.</summary>
		public static string Cycle() {
			var cycle = MB.WorldStateService.Cycle;
			// With no settlement finished yet there are no games to count.
			string games = cycle.gamesPlayedInCycle > 0
				? Loc.T("worldmap.cycle.games", new { won = cycle.gamesWonInCycle, played = cycle.gamesPlayedInCycle })
				: null;
			return Spoken.Join(CycleOver ? null : Loc.T("worldmap.cycle.year", new { year = WorldMB.WorldCalendarService.Year + 1 }), Left(), games);
		}

		private static int YearsLeft => WorldMB.WorldCalendarService.YearsInCycle - WorldMB.WorldCalendarService.Year;

		private static bool CycleOver => WorldMB.WorldCalendarService.IsStormAboutToCome() || YearsLeft <= 0;

		/// <summary>"3 years left in cycle", or that the blightstorm is coming.</summary>
		public static string Left() => CycleOver
			? Loc.T("worldmap.cycle.storm")
			: Localization.Plurals.Text("worldmap.cycle.years_left", YearsLeft, new { count = YearsLeft });

		// ---- the citadel level ----

		/// <summary>"Level 5, 120 experience to next level".</summary>
		public static string Level() {
			var level = MB.MetaStateService.Level;
			return Loc.T("worldmap.level.summary", new { level = level.level, left = Mathf.Max(0, level.targetExp - level.exp) });
		}

		// ---- citadel resources ----

		/// <summary>Every citadel resource the player holds, "12 Food Stockpiles" each, as the
		/// currencies bar counts them.</summary>
		public static IEnumerable<string> Currencies() {
			bool any = false;
			foreach (MetaCurrencyModel model in MB.Settings.metaCurrencies) {
				int amount = MB.MetaEconomyService.GetAmount(model);
				if (amount <= 0) continue;
				any = true;
				yield return GameData.Amount(amount, model.DisplayName);
			}
			if (!any) yield return Loc.T("worldmap.currencies.none");
		}

		// ---- seals ----

		/// <summary>"Seal fragments: 3".</summary>
		public static string Fragments() => Fragments(MB.WorldStateService.Cycle.sealFragments.ToString());

		public static string Fragments(string count)
			=> Loc.T("worldmap.fact", new { label = GameData.Text(Texts.SealFragments), value = count });

		/// <summary>The seal fragments held, then the highest seal ever reforged and, in the game's
		/// own sentences, what it pays. One line each.</summary>
		public static IEnumerable<string> Seals() {
			yield return Fragments();
			var seals = WorldMB.WorldSealsService;
			if (!seals.WasAnySealEverCompleted()) {
				yield return Loc.T("worldmap.seals.none");
				yield break;
			}
			var seal = seals.GetHighestWonSeal();
			yield return Loc.T("worldmap.seals.highest", new { name = seal.displayName.Text });
			yield return GameData.Text("WorldUI_FieldTooltip_Seal_Rewards", MB.TextsService.GetPercentage(seal.rewardsMultiplier.RoundToPerc()));
			yield return GameData.Text("WorldUI_CapitalPanel_SealPanel_Tooltip", seal.bonusYearsPerCycle);
		}

		// ---- embarking from the cursor's hex ----

		/// <summary>Whether the hex can be embarked on, or why not; how far a caravan reaches, from
		/// which town, and the way there: "Cannot Embark: Out of reach. Embarkation Range 3 from
		/// Haven, 2 se, 1 s".</summary>
		public static string Embark(HexInfo hex) {
			if (hex == null) return null;
			var map = WorldMB.WorldMapService;
			string status = hex.Revealed && map.IsPlayable(hex.Field) && map.CanBePicked(hex.Field)
				? Loc.T("worldmap.embark.can")
				: Loc.T("worldmap.fact", new { label = Loc.T("scanner.world.biomes.unavailable"), value = WhyNot(hex) });

			// The game takes the latest town, or the capital, as the start, and lets a caravan go
			// a path one field shorter than its range figure (WorldPathfindingService.InRange).
			var town = map.FindLastTown();
			int count = Mathf.Max(0, map.GetDistanceToStartTown(town.field) - 1);
			string range = Loc.T("worldmap.embark.range");
			string name = map.IsCapital(town.field) ? Loc.T("worldmap.embark.capital") : MB.WorldStateService.GetDisplayNameFor(town.field);
			string way = HexGeometry.Path(hex.Position, town.field);
			return status + ". " + (string.IsNullOrEmpty(way)
				? Loc.T("worldmap.embark.from_here", new { range, count })
				: Loc.T("worldmap.embark.from", new { range, count, name, way }));
		}

		private static string WhyNot(HexInfo hex) {
			if (!hex.Revealed) return Loc.T("worldmap.embark.unexplored");
			if (hex.IsCapital) return HexReadout.KindText(hex);
			// With the storm near, no other land can be embarked on either: that is the reason to give.
			if (!hex.Field.IsSealedBiome() && WorldMB.WorldCalendarService.IsStormAboutToCome()) return HexReadout.RefusalText(hex);
			return hex.HasEvent ? HexReadout.KindText(hex) : HexReadout.WhyNotSettle(hex);
		}
	}
}
