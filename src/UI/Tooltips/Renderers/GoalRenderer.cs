using System.Collections.Generic;
using Eremite;
using Eremite.Model;
using Eremite.Model.Goals;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// A deed, from a <see cref="GoalModel"/>. What the game's GoalTooltip and StaticGoalSlot
	/// show (name, category, objective, rewards) and what the deeds popup's GoalSlot adds: the
	/// progress counter, or that the deed is completed, waits for its reward to be collected, or
	/// is locked. Then the things the objective is about, as links, and each reward as a link.
	/// </summary>
	public sealed class GoalRenderer: DetailsRenderer<GoalModel> {
		private const string Progress = "GameUI_GoalsPopup_OrderType_Progress";
		private const string Completed = "GameUI_Orders_CompletedLower";
		private const string OnlyInCitadel = "WorldUI_GoalsPopup_Slot_OnlyInCitadel";
		private const string LockedInDemo = "WorldUI_CapitalPanel_LockedText";

		protected override string Name(GoalModel goal) => goal.displayName.Text;

		protected override void Render(GoalModel goal, DetailsDoc doc) {
			if (goal.label != null) doc.Line(goal.label.displayName.Text);
			// An objective is written from the fields of its class, and a model the game left
			// unfinished throws there.
			string description = EffectFacts.Try(() => goal.Description);
			doc.Text(description);
			if (MetaFacts.Ready) State(goal, doc);

			var things = Concerns(goal);
			// Goods named by icons in the objective are linked from that line already.
			foreach (object named in TextLinks.In(description)) things.Remove(named);
			EffectFacts.Concerns(things, doc);
			MetaRewards.Write(goal.rewards, doc, withHeading: true);
		}

		// The counter of the deeds popup's slot.
		private static void State(GoalModel goal, DetailsDoc doc) {
			if (goal.IsLockedByDemo()) {
				doc.Line(GameData.Text(LockedInDemo));
				return;
			}
			if (goal.IsLockedByDLC()) {
				doc.Line(MB.DLCsService.GetLockedHeaderText(goal.dlc));
				return;
			}
			var state = StateOf(goal);
			// A deed of the cycle that is not running has no state.
			if (state == null) return;
			if (state.rewarded) {
				doc.Line(GameData.Text(Completed));
			} else if (MB.GoalsService.IsCompleted(goal)) {
				doc.Line(Loc.T("tooltips.deed.to_collect"));
				if (GameData.InSettlement) doc.Line(GameData.Text(OnlyInCitadel));
			} else {
				doc.Fact(GameData.Text(Progress), EffectFacts.Try(() => goal.GetMetaProgressText(state)));
			}
		}

		private static GoalState StateOf(GoalModel goal) {
			var goals = MB.MetaStateService.Goals?.goals;
			if (goals == null) return null;
			foreach (var state in goals)
				if (state != null && state.model == goal.Name) return state;
			return null;
		}

		// The things a deed's objective is about, from the typed fields of the goal classes: the
		// modifier, building, species, good, trader, glade event or effect it names, and the
		// difficulty it must be done on. Kinds with no page of their own (a biome, a seal, a
		// category of needs) are named by the objective's text only.
		private static List<object> Concerns(GoalModel goal) {
			var things = new List<object>();
			switch (goal) {
				case WinGamesWithModifierGoalModel g: Add(things, g.modifier); break;
				case AssaultTraderGoalModel g: Add(things, g.trader); break;
				case DepositsDepletedGoalModel g: AddAll(things, g.deposits); break;
				case HouseFullyUpgradedGoalModel g: AddAll(things, g.houses); break;
				case ObtainBlueprintsGoalModel g: AddAll(things, g.buildings); break;
				case SolveRelicInTimeGoalModel g: AddAll(things, g.relics); break;
				case VillagersKilledWithEffectGoalModel g: AddAll(things, g.effects); break;
				case WinGamesWithBuildingsGoalModel g: Add(things, g.building); Add(things, g.substitute); break;
				case WinGamesWithGoodsGoalModel g:
					if (g.good != null) Add(things, g.good.good);
					break;
				case WinGamesWithRacePopulationGoalModel g: Add(things, g.race); break;
				case WinGameWithRaceOnGivenDayGoalModel g: Add(things, g.race); break;
				case WinGameWithPopulationAndBuildingsGoalModel g:
					Add(things, g.race);
					if (g.buildings != null)
						foreach (var needed in g.buildings) {
							if (needed == null) continue;
							Add(things, needed.building);
							Add(things, needed.substitute);
						}
					break;
				case WinGamesWithRelicSolvedGoalModel g: AddAll(things, g.relics); break;
				case WinGamesWithRelicsStandingGoalModel g: Add(things, g.relic); break;
				case WinWithPaymentGoalModel g: Add(things, g.payment); break;
			}
			Add(things, goal.minDifficulty);
			return things;
		}

		private static void AddAll<T>(List<object> things, T[] models) where T : UnityEngine.Object {
			if (models == null) return;
			foreach (var model in models) Add(things, model);
		}

		private static void Add(List<object> things, UnityEngine.Object model) {
			if (model == null || things.Contains(model)) return;
			things.Add(model);
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	using Eremite.Model.Goals;

	public static partial class DetailsDev {
		/// <summary>The deed with this model name, or the first whose model name or display
		/// name contains the text.</summary>
		public static GoalModel Goal(string name) =>
			FindEffectKind(GameData.Settings.goals, name, goal => goal.displayName.Text);

		/// <summary>The first deed of the class with this name
		/// ("WinGamesWithModifierGoalModel"), or of a class whose name contains the text.
		/// <paramref name="skip"/> passes over that many matches.</summary>
		public static GoalModel GoalOfType(string typeName, int skip = 0) {
			foreach (bool exact in new[] { true, false })
				foreach (var goal in GameData.Settings.goals) {
					if (goal == null) continue;
					string type = goal.GetType().Name;
					if (exact ? type != typeName : !EffectKindContains(type, typeName)) continue;
					if (skip-- <= 0) return goal;
				}
			return null;
		}
	}
}
#endif
