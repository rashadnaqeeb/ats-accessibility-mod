using System;
using System.Collections.Generic;
using System.Text;
using Eremite;
using Eremite.Characters.Villagers;
using Eremite.Model;
using Eremite.Model.Goals;
using Eremite.Model.State;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>A world map modifier. What the game's WorldFieldModifierTooltip shows: the
	/// effect, the note about rewards under a negative one, and the deed for winning with it.
	/// The rewards themselves are named too.</summary>
	public sealed class WorldModifierRenderer: DetailsRenderer<ModifierModel> {
		protected override string Name(ModifierModel model) => model.DisplayName;

		public override string Does(object thing) => EffectFacts.Does(((ModifierModel)thing).effect);

		protected override void Render(ModifierModel model, DetailsDoc doc) {
			var effect = model.effect;
			if (effect == null) return;
			EffectFacts.Write(effect, doc, afterDescription: effect.IsPositive
				? (Action<DetailsDoc>)null
				: after => after.Text(GameData.Text("WorldUI_FieldTooltip_RewardsSufix")));

			if (model.rewards != null)
				foreach (var reward in model.rewards) {
					if (reward == null || reward.currency == null) continue;
					doc.Fact(Loc.T("tooltips.modifier.reward"),
						GameData.Amount(reward.amount, reward.DisplayName),
						reward.currency.good);
				}
			Goal(model, doc);
		}

		/// <summary>The deed for winning with this modifier, as the game's tooltip finds it: its
		/// sentence, and whether it is done. Also the last part of a modifier hex's page.</summary>
		internal static void Goal(ModifierModel model, DetailsDoc doc) {
			try {
				WinGamesWithModifierGoalModel goal = null;
				foreach (var candidate in GameData.Settings.goals) {
					if (!(candidate is WinGamesWithModifierGoalModel win) || win.modifier != model) continue;
					if (win.isLegacy || !win.HasAccessTo()) continue;
					goal = win;
					break;
				}
				if (goal == null) {
					doc.Text(GameData.Text("WorldUI_FieldTooltip_ModifierGoal_None"));
					return;
				}
				// The tooltip heads it "Deed"; here the word leads the sentence.
				doc.Fact(GameData.Text("Label_MetaGoal"), goal.Description, goal);
				if (MB.GoalsService.IsCompleted(goal)) doc.Line(Loc.T("tooltips.modifier.goal_completed"));
			} catch (Exception e) {
				Main.Log?.Error("[details] goal of " + model.Name + " threw: " + e.Message);
			}
		}
	}

	/// <summary>A difficulty (prestige) modifier: the short text the difficulty tooltip shows
	/// for it, then its effect.</summary>
	public sealed class AscensionModifierRenderer: DetailsRenderer<AscensionModifierModel> {
		protected override string Name(AscensionModifierModel model) {
			string name = model.effect != null ? model.effect.DisplayName : null;
			return string.IsNullOrWhiteSpace(TextUtil.StripRichText(name)) ? model.shortDesc.Text : name;
		}

		public override string Does(object thing) => EffectFacts.OneLine(((AscensionModifierModel)thing).shortDesc.Text);

		protected override void Render(AscensionModifierModel model, DetailsDoc doc) {
			doc.Text(model.shortDesc.Text);
			if (model.effect != null) EffectFacts.Write(model.effect, doc);
		}
	}

	/// <summary>
	/// A forest mystery: a <see cref="SimpleSeasonalEffectModel"/>, a
	/// <see cref="ConditionalSeasonalEffectModel"/>, or the settlement's live
	/// <see cref="SeasonalEffectState"/> for one. What the game's SeasonSimpleEffectTooltip and
	/// SeasonConditionalEffectTooltip show: description, label, season, the hostility level it
	/// needs, whether it is active now, and for a conditional one its conditions, its villager
	/// effect and how many villagers it affects.
	/// </summary>
	public sealed class SeasonalEffectRenderer: DetailsRenderer {
		public override bool Handles(object thing) =>
			thing is SimpleSeasonalEffectModel || thing is ConditionalSeasonalEffectModel
			|| thing is SeasonalEffectState || thing is SeasonalEffect;

		// The model behind any of them: a settlement's state and a world map field's entry
		// (name and type) both name their model.
		internal static ISeasonalEffectModel Model(object thing) {
			string name;
			switch (thing) {
				case SeasonalEffectState state: name = state.model; break;
				case SeasonalEffect entry: name = entry.name; break;
				default: return thing as ISeasonalEffectModel;
			}
			var settings = GameData.Settings;
			if (settings == null || string.IsNullOrEmpty(name)) return null;
			if (settings.ContainsSimpleSeasonalEffect(name)) return settings.GetSimpleSeasonalEffect(name);
			if (settings.ContainsConditionalSeasonalEffect(name)) return settings.GetConditionalSeasonalEffect(name);
			return null;
		}

		public override string Name(object thing) => Model(thing)?.DisplayName;

		public override string Does(object thing) => Does(Model(thing));

		public override string Title(object thing) {
			var model = Model(thing);
			if (model == null) return null;
			// A mystery that grows with hostility or the years carries its stacks in the
			// settlement's state.
			int stacks = 1;
			if (thing is SeasonalEffectState given) stacks = given.stacks;
			else if (GameData.InSettlement
				&& GameMB.StateService.SeasonalEffects.effects.TryGetValue(model.Name, out var live)) stacks = live.stacks;
			return EffectFacts.WithStacks(model.DisplayName, stacks);
		}

		public override void Render(object thing, DetailsDoc doc) {
			switch (Model(thing)) {
				case SimpleSeasonalEffectModel simple:
					if (simple.effect == null) return;
					// The effect's own label gives way to the mystery's.
					EffectFacts.Write(simple.effect, doc, withLabel: false, afterDescription: after =>
						When(simple, GameData.Settings.simpleSeasonEffectsLabel, after));
					break;
				case ConditionalSeasonalEffectModel conditional:
					doc.Text(conditional.description.Text);
					When(conditional, GameData.Settings.conditionalSeasonEffectsLabel, doc);
					Conditional(conditional, doc);
					break;
			}
		}

		// Label, season, hostility level and whether it is active now.
		private static void When(ISeasonalEffectModel model, LabelModel label, DetailsDoc doc) {
			bool live = GameData.InSettlement;
			if (label != null) doc.Line(label.displayName.Text);
			doc.Line(GameData.Text("WorldUI_SeasonConditionalEffectTooltip_Season", model.Season.Localize()));
			int hostility = live ? GameMB.SeasonEffectsService.GetMinHostility(model) : model.HostilityLevel;
			doc.Line(GameData.Text("WorldUI_SeasonConditionalEffectTooltip_Hostility", hostility));
			if (!live) return;
			// Active as the tooltip's frame colour says it: the level is reached and it is the season.
			var service = GameMB.SeasonEffectsService;
			bool reached = model is SimpleSeasonalEffectModel simple
				? service.IsReached(simple)
				: model is ConditionalSeasonalEffectModel conditional && service.IsReached(conditional);
			bool active = reached && model.Season == GameMB.CalendarService.Season;
			doc.Line(Loc.T(active ? "tooltips.modifier.active" : "tooltips.modifier.inactive"));
		}

		/// <summary>What a mystery does, on one line: its effect, or what it does to villagers and
		/// the needs that keep it off.</summary>
		private static string Does(ISeasonalEffectModel mystery) {
			if (mystery is SimpleSeasonalEffectModel simple) return EffectFacts.Does(simple.effect);
			if (!(mystery is ConditionalSeasonalEffectModel model)) return null;
			var conditions = model.conditions ?? new NeedCategoryCondition[0];
			return EffectFacts.OneLine(EffectFacts.Try(() => model.villagerEffect?.Description) + "\n"
				+ (conditions.Length > 0 ? EffectFacts.Try(() => GameData.Text(model.statusText.key, StatusSuffix(conditions))) : null));
		}

		private static void Conditional(ConditionalSeasonalEffectModel model, DetailsDoc doc) {
			var conditions = model.conditions ?? new NeedCategoryCondition[0];
			if (conditions.Length > 0)
				doc.Line(EffectFacts.Try(() => GameData.Text(model.statusText.key, StatusSuffix(conditions))));

			var perk = model.villagerEffect;
			if (perk != null) {
				// The villager effect's page is its name and description: both are here.
				string description = EffectFacts.Try(() => perk.Description);
				if (string.IsNullOrWhiteSpace(TextUtil.StripRichText(description))) doc.Line(perk.displayName.Text);
				else doc.Fact(perk.displayName.Text, description);
			}

			bool live = GameData.InSettlement;
			var races = model.races ?? new RaceModel[0];
			if (live && perk != null) {
				int affected = 0;
				foreach (Villager villager in GameMB.VillagersService.Villagers.Values)
					if (Array.IndexOf(races, villager.raceModel) >= 0 && villager.IsAffectedBy(model)) affected++;
				doc.Line(GameData.Text("WorldUI_SeasonConditionalEffectTooltip_AffectedCounter", affected, Population(races)));
			}

			// One line per condition, as the tooltip has one row of bars per condition: the
			// species it applies to and how many of their villagers meet it.
			foreach (var condition in conditions) {
				if (condition == null || condition.category == null) continue;
				var affectedRaces = new List<RaceModel>();
				foreach (var race in races) {
					if (race == null || !race.HaveNeedFromCategory(condition.category)) continue;
					// In a settlement only its own species count, as in the game's tooltip.
					if (live && !GameMB.RacesService.HasRace(race)) continue;
					affectedRaces.Add(race);
				}
				if (affectedRaces.Count == 0) continue;
				string category = condition.category.displayName.Text;
				int met = 0;
				if (live)
					foreach (Villager villager in GameMB.VillagersService.Villagers.Values)
						if (affectedRaces.Contains(villager.raceModel)
							&& villager.CountFulfilledNeeds(condition.category) >= condition.amount) met++;
				doc.List(affectedRaces, species => live
					? Loc.T("tooltips.modifier.condition_progress",
						new { category, amount = condition.amount, species, met, total = Population(affectedRaces) })
					: Loc.T("tooltips.modifier.condition", new { category, amount = condition.amount, species }),
					race => race.displayName.Text);
				// The tooltip has a bar for each step on the way: the villagers with at least one, two...
				if (live)
					for (int step = 1; step < condition.amount; step++) {
						int some = 0;
						foreach (Villager villager in GameMB.VillagersService.Villagers.Values)
							if (affectedRaces.Contains(villager.raceModel) && villager.CountFulfilledNeeds(condition.category) >= step) some++;
						doc.Line(Loc.T("tooltips.modifier.condition_step", new { amount = step, met = some, total = Population(affectedRaces) }));
					}
			}
		}

		// " Housing x1; Clothing x2": what the game puts into the status text, in its own
		// punctuation, without the capitals a screen reader would spell out.
		private static string StatusSuffix(NeedCategoryCondition[] conditions) {
			var suffix = new StringBuilder();
			foreach (var condition in conditions) {
				if (condition == null || condition.category == null) continue;
				if (suffix.Length > 0) suffix.Append(';');
				suffix.Append(' ').Append(condition.category.displayName.Text).Append(" x").Append(condition.amount);
			}
			return suffix.ToString();
		}

		private static int Population(IEnumerable<RaceModel> races) {
			int total = 0;
			foreach (var race in races)
				if (race != null) total += GameMB.VillagersService.GetRaceAmount(race.Name);
			return total;
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	public static partial class DetailsDev {
		/// <summary>The world map modifier with this model name, or the first whose model name
		/// or display name contains the text.</summary>
		public static ModifierModel Modifier(string name) =>
			FindEffectKind(GameData.Settings.modifiers, name, modifier => modifier.DisplayName);

		/// <summary>The difficulty modifier with this model name, or the first whose model name
		/// or short text contains the text.</summary>
		public static AscensionModifierModel AscensionModifier(string name) =>
			FindEffectKind(GameData.Settings.ascensionModifiers, name, modifier => modifier.shortDesc.Text);

		/// <summary>The forest mystery with this model name, or the first whose model name or
		/// display name contains the text: simple ones first, then conditional ones.</summary>
		public static object SeasonalEffect(string name) {
			var settings = GameData.Settings;
			return (object)FindEffectKind(settings.simpleSeasonalEffects, name, effect => effect.DisplayName)
				?? FindEffectKind(settings.conditionalSeasonalEffects, name, effect => effect.DisplayName);
		}

		/// <summary>The live state of a mystery of this settlement, by a part of its model
		/// name. With no name, the first.</summary>
		public static SeasonalEffectState Mystery(string name = null) {
			if (!GameData.InSettlement) return null;
			foreach (var state in GameMB.StateService.SeasonalEffects.effects.Values)
				if (string.IsNullOrEmpty(name) || EffectKindContains(state.model, name)) return state;
			return null;
		}

		/// <summary>The mysteries of this settlement, one a line: model name, kind, stacks and
		/// whether the game has it active.</summary>
		public static string Mysteries() {
			if (!GameData.InSettlement) return "(not in a settlement)";
			var text = new StringBuilder();
			foreach (var state in GameMB.StateService.SeasonalEffects.effects.Values)
				text.Append(state.model).Append("  ").Append(state.type).Append(" x").Append(state.stacks)
					.Append(state.isActive ? " active" : "").Append('\n');
			return text.ToString();
		}
	}
}
#endif
