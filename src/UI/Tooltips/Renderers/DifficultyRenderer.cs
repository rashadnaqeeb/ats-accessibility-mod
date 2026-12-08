using Eremite.Model;
using Eremite.Model.Configs;
using Eremite;
using Eremite.WorldMap;
using Eremite.WorldMap.UI;
using UnityEngine;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>A difficulty as it plays out somewhere: the game's difficulty tooltip takes a
	/// biome, or the biome's two configs, and shows the forest mysteries and the hostility the
	/// difficulty has there.</summary>
	public sealed class DifficultyDetails {
		public readonly DifficultyModel Difficulty;
		public readonly SeasonsConfig Seasons;
		public readonly BiomeDifficultyConfig Config;
		/// <summary>False where the game hides the three lines about forest mysteries (a custom
		/// game and the daily expedition set those elsewhere).</summary>
		public readonly bool SeasonalEffects;

		public DifficultyDetails(DifficultyModel difficulty, SeasonsConfig seasons, BiomeDifficultyConfig config, bool seasonalEffects = true) {
			Difficulty = difficulty;
			Seasons = seasons;
			Config = config;
			SeasonalEffects = seasonalEffects;
		}

		public DifficultyDetails(DifficultyModel difficulty, BiomeModel biome, bool seasonalEffects = true)
			: this(difficulty, biome != null ? biome.seasons : null, biome != null ? biome.difficulty : null, seasonalEffects) { }

		/// <summary>The field about to be embarked on: what a win takes and pays there, which the
		/// embark screen shows for the difficulty picked. Null elsewhere.</summary>
		public WorldField Field;

		/// <summary>One of the difficulties a picker offers.</summary>
		public static DifficultyDetails In(DifficultyPicker picker, DifficultyModel difficulty)
			=> difficulty == null ? null : new DifficultyDetails(difficulty, picker.biome, picker.ShouldShowSeasonalEffectsOnTooltip()) {
				Field = picker is EmbarkDifficultyPicker embark ? embark.field : null,
			};
	}

	/// <summary>
	/// A difficulty, from a <see cref="DifficultyModel"/> or a <see cref="DifficultyDetails"/>
	/// that names where it is played. What the game's DifficultyTooltip shows: name,
	/// description, the numbers of negative and positive forest mysteries, and for a biome the
	/// range of their strength, the hostility multiplier and the highest hostility level. Then
	/// the modifiers of a prestige difficulty, one a line as DifficultyTooltipAscensionSlot
	/// writes them, each a link; a lower difficulty's, which the tooltip leaves out, with what they
	/// do. On the embark screen also what a win takes and pays, as its summary has them. A bare
	/// model shows what does not depend on the biome.
	/// </summary>
	public sealed class DifficultyRenderer: DetailsRenderer {
		// The game's key has the space.
		private const string NegativeEffects = "WorldUI_DifficultyTooltip_Negative Effects";
		private const string PositiveEffects = "WorldUI_DifficultyTooltip_PositiveEffects";
		private const string EffectsRange = "WorldUI_DifficultyTooltip_EffectsRange";
		private const string HostilityMultiplier = "WorldUI_DifficultyTooltip_HostilityMultiplier";
		private const string MaxHostility = "WorldUI_DifficultyTooltip_MaxHostility";
		private const string Ascension = "Common_Ascension";

		public override bool Handles(object thing) => thing is DifficultyModel || thing is DifficultyDetails;

		private static DifficultyModel Model(object thing, out DifficultyDetails details) {
			details = thing as DifficultyDetails;
			return details != null ? details.Difficulty : thing as DifficultyModel;
		}

		public override string Name(object thing) {
			var difficulty = Model(thing, out _);
			return difficulty != null ? difficulty.GetDisplayName() : null;
		}

		public override void Render(object thing, DetailsDoc doc) {
			var difficulty = Model(thing, out var details);
			if (difficulty == null) return;
			doc.Text(difficulty.GetDescription());
			var field = details != null ? details.Field : null;
			var reputation = field != null ? field.Biome.difficulty.GetDataFor(difficulty).reputation : null;
			if (reputation != null) {
				doc.Fact(GameData.Text("WorldUI_FieldPanel_ReputationTooltip_Header"), reputation.reputationToWin.ToString());
				doc.Fact(GameData.Text("WorldUI_FieldPanel_ReputationPenaltyTooltip_Header"), reputation.reputationPenaltyToLoose.ToString());
			}

			if (details == null || details.SeasonalEffects) {
				doc.Fact(GameData.Text(NegativeEffects), difficulty.negativeEffects.ToString());
				doc.Fact(GameData.Text(PositiveEffects), difficulty.positiveEffects.ToString());
				if (details != null) doc.Fact(GameData.Text(EffectsRange), Range(details.Seasons));
			}
			var hostility = Hostility(details, difficulty);
			if (hostility != null) {
				// "x1.5", as the tooltip writes the multiplier.
				doc.Fact(GameData.Text(HostilityMultiplier), "x" + hostility.multiplayer);
				if (hostility.levels != null) doc.Fact(GameData.Text(MaxHostility), hostility.levels.Length.ToString());
			}

			Modifiers(difficulty, doc);

			if (reputation == null) return;
			doc.Heading(GameData.Text("WorldUI_FieldPanel_Rewards"));
			foreach (var currency in MB.MetaEconomyService.GetCurrenciesFor(field.CubicPos, difficulty)) {
				var model = MB.Settings.GetMetaCurrency(currency.name);
				doc.Line(GameData.Amount(currency.amount, model.DisplayName), model.good);
			}
			doc.Line(GameData.Amount(difficulty.sealFramentsForWin, GameData.Text(Eremite.Texts.SealFragments)));
			// SummaryPanel.GetPossibleExpPoints
			doc.Line(GameData.Text("WorldUI_FieldPanel_ExpCounter",
				Mathf.RoundToInt(reputation.reputationToWin * field.Biome.reputationToExpWinRatio * difficulty.expMultiplier)));
		}

		private static void Modifiers(DifficultyModel difficulty, DetailsDoc doc) {
			if (difficulty.modifiers == null) return;
			int shown = 0;
			foreach (var modifier in difficulty.modifiers) {
				if (modifier == null) continue;
				if (!difficulty.isAscension) {
					// The placeholder of a difficulty that adds nothing has no name.
					if (modifier.effect == null || GameData.IsMissing(modifier.effect.DisplayName)) continue;
					// Pioneer's hidden modifier borrows a Prestige effect, whose text is wrong there:
					// the short text is what the game shows.
					if (modifier.isShown || modifier.shortDesc.Text == modifier.effect.DisplayName) doc.Line(OrderRenderer.FullLine(modifier.effect), modifier.effect);
					else doc.Line(modifier.shortDesc.Text);
					continue;
				}
				if (!modifier.isShown) continue;
				// "Prestige 3", the slot's label, with the number in figures: a roman numeral
				// is read out as letters.
				doc.Fact(GameData.Text(Ascension) + " " + (++shown), modifier.shortDesc.Text, modifier);
			}
		}

		private static HostilityDifficulty Hostility(DifficultyDetails details, DifficultyModel difficulty) {
			var config = details != null ? details.Config : null;
			if (config == null || config.difficultiesData == null || config.difficultiesData.Count == 0) return null;
			var data = config.GetDataFor(difficulty);
			return data != null ? data.hostility : null;
		}

		// "Weak - Strong": the labels of the cheapest and the dearest forest mystery of the
		// biome, in the order of the tooltip's sorted list.
		private static string Range(SeasonsConfig seasons) {
			if (seasons == null) return null;
			LabelModel least = null, most = null;
			int low = int.MaxValue, high = int.MinValue;
			if (seasons.simpleEffects != null)
				foreach (var effect in seasons.simpleEffects)
					if (effect != null) Widen(effect.difficultyCost, effect.costLabel, ref low, ref least, ref high, ref most);
			if (seasons.conditionalEffects != null)
				foreach (var effect in seasons.conditionalEffects)
					if (effect != null) Widen(effect.difficultyCost, effect.costLabel, ref low, ref least, ref high, ref most);
			if (least == null || most == null) return null;
			return least.displayName.Text + " - " + most.displayName.Text;
		}

		// The first of the cheapest and the last of the dearest, as a stable sort leaves them.
		private static void Widen(int cost, LabelModel label, ref int low, ref LabelModel least, ref int high, ref LabelModel most) {
			if (label == null) return;
			if (cost < low) {
				low = cost;
				least = label;
			}
			if (cost >= high) {
				high = cost;
				most = label;
			}
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	using ATSAccessibility.UI.Tooltips.Renderers;
	using Eremite.Model;

	public static partial class DetailsDev {
		/// <summary>The difficulty with this index (0 is the lowest). Null when there is
		/// none.</summary>
		public static DifficultyModel Difficulty(int index) {
			foreach (var difficulty in GameData.Settings.difficulties)
				if (difficulty != null && difficulty.index == index) return difficulty;
			return null;
		}

		/// <summary>A difficulty as it plays out on a biome, found by model name or by a part
		/// of its model name or display name.</summary>
		public static DifficultyDetails DifficultyIn(int index, string biome, bool seasonalEffects = true) =>
			new DifficultyDetails(Difficulty(index),
				FindEffectKind(GameData.Settings.biomes, biome, model => model.displayName.Text), seasonalEffects);
	}
}
#endif
