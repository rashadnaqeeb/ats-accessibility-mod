using System;
using Eremite;
using Eremite.Model;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>A resolve effect as it acts on one species: what the game's
	/// RaceResolveEffectTooltip is shown for. Pass one to <see cref="Details.Of(object)"/> or
	/// link a line to it.</summary>
	public sealed class RaceResolveEffect {
		public readonly RaceModel Race;
		public readonly ResolveEffectModel Effect;

		public RaceResolveEffect(RaceModel race, ResolveEffectModel effect) {
			Race = race;
			Effect = effect;
		}

		public override bool Equals(object other) =>
			other is RaceResolveEffect that && that.Race == Race && that.Effect == Effect;

		public override int GetHashCode() =>
			(Race != null ? Race.GetHashCode() : 0) * 397 ^ (Effect != null ? Effect.GetHashCode() : 0);
	}

	/// <summary>
	/// A resolve effect, from a <see cref="ResolveEffectModel"/> or a
	/// <see cref="RaceResolveEffect"/>. What the game's ResolveEffectTooltip shows (name,
	/// description, label, resolve), and for a species living in this settlement what its
	/// RaceResolveEffectTooltip adds: villagers affected, average and maximum bonus.
	/// </summary>
	public sealed class ResolveEffectRenderer: DetailsRenderer {
		// Labels the game keeps in its tooltip prefabs.
		private const string ResolveKey = "GameUI_ResolveEffectTooltip_Resolve";
		private const string AffectedKey = "GameUI_RaceResolveEffectTooltip_Affected";
		private const string AverageKey = "GameUI_RaceResolveEffectTooltip_Average";
		private const string MaxKey = "GameUI_RaceResolveEffectTooltip_Max";

		public override bool Handles(object thing) => thing is ResolveEffectModel || thing is RaceResolveEffect;

		private static ResolveEffectModel Model(object thing, out RaceModel race) {
			race = null;
			if (thing is RaceResolveEffect pair) {
				race = pair.Race;
				return pair.Effect;
			}
			return thing as ResolveEffectModel;
		}

		public override string Name(object thing) {
			var effect = Model(thing, out _);
			return effect != null ? effect.displayName.Text : null;
		}

		public override string Does(object thing) => EffectFacts.OneLine(Model(thing, out _)?.description.Text);

		public override string Title(object thing) {
			var effect = Model(thing, out var race);
			if (effect == null) return null;
			string name = effect.displayName.Text;
			return race != null
				? Loc.T("tooltips.resolve.for_species", new { effect = name, species = race.pluralName.Text })
				: name;
		}

		public override void Render(object thing, DetailsDoc doc) {
			var effect = Model(thing, out var race);
			if (effect == null) return;

			doc.Text(effect.description.Text);
			if (effect.label != null) doc.Line(effect.label.displayName.Text);
			doc.Fact(SpeciesText.Label(ResolveKey), SpeciesText.Signed(effect.GetScalledAmount()));

			if (!GameData.InSettlement) return;
			var resolve = GameMB.ResolveService;
			// The stacks behind the game's maximum: a global effect's, else this species' own.
			int stacks = resolve.GetGlobalEffectStacks(effect);
			if (SpeciesText.Present(race)) {
				string raceName = race.Name;
				if (stacks <= 0) stacks = resolve.GetRaceEffectStacks(raceName, effect);
				doc.Fact(SpeciesText.Label(AffectedKey), resolve.GetAmountOfImpacted(raceName, effect).ToString());
				doc.Fact(SpeciesText.Label(AverageKey),
					SpeciesText.Signed(resolve.GetRoundedAverageResolveImpact(raceName, effect)));
				// The game writes an infinity sign here, which a synthesizer may skip.
				doc.Fact(SpeciesText.Label(MaxKey), effect.displayAsInfinite
					? Loc.T("tooltips.resolve.no_limit")
					: SpeciesText.Signed(effect.GetScalledAmount() * Math.Max(1, stacks)));
			}
			if (effect.stacks && stacks > 0)
				doc.Fact(Loc.T("tooltips.resolve.stacks"), stacks.ToString());
		}
	}

	/// <summary>What the species, need and resolve renderers share: the game's own labels and
	/// counters, and whether a species lives in this settlement.</summary>
	internal static class SpeciesText {
		/// <summary>A label of the game's own, by its text key, without the colon some of them
		/// end in ("Free workers:").</summary>
		public static string Label(string gameKey) =>
			TextUtil.WithoutColon(GameData.Text(gameKey) ?? "");

		/// <summary>A resolve amount as the game writes it: "+5", "-3", "0".</summary>
		public static string Signed(int amount) => MB.RichTextService.GetFormatedCounter(amount);

		/// <summary>A text field of a model, or null when the game left it without a key.</summary>
		public static string Of(LocaText text) => text != null && text.HasText ? text.Text : null;

		/// <summary>True when villagers of this species will start leaving once resolve has fallen as
		/// far as it is going.</summary>
		public static bool WillLeave(string race) =>
			GameMB.VillagersService.GetRaceAmount(race) > 0 && !GameMB.ResolveService.IsRaceLeaving(race) && GameMB.ResolveService.WillRaceLeave(race);

		/// <summary>True when the species is one of this settlement's. Only then do the
		/// settlement's services know it: their tables are keyed by the species in play.</summary>
		public static bool Present(RaceModel race) =>
			race != null && GameData.InSettlement && GameMB.RacesService.HasRace(race);
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	using ATSAccessibility.UI.Tooltips.Renderers;

	// Finders for the dev server's eval, which sees only public members.
	public static partial class DetailsDev {
		/// <summary>The resolve effect with this model name ("Homelessness Penalty"), or the
		/// first whose model name or shown name contains the text, ignoring case.</summary>
		public static ResolveEffectModel ResolveEffect(string name) {
			var effects = GameData.Settings.resolveEffects;
			foreach (var effect in effects)
				if (effect.Name == name) return effect;
			foreach (var effect in effects)
				if (effect.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return effect;
			foreach (var effect in effects)
				if ((effect.displayName.Text ?? "").IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return effect;
			return null;
		}

		/// <summary>A resolve effect as it acts on a species, both found by name.</summary>
		public static RaceResolveEffect RaceResolveEffect(string race, string effect) =>
			new RaceResolveEffect(Race(race), ResolveEffect(effect));
	}
}
#endif
