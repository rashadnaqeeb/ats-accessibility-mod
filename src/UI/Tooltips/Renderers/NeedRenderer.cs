using System;
using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Model;
using Eremite.Model.Needs;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>A need as one species has it: what the game's RaceNeedTooltip is shown for.
	/// Pass one to <see cref="Details.Of(object)"/> or link a line to it.</summary>
	public sealed class RaceNeed {
		public readonly RaceModel Race;
		public readonly NeedModel Need;

		public RaceNeed(RaceModel race, NeedModel need) {
			Race = race;
			Need = need;
		}

		public override bool Equals(object other) =>
			other is RaceNeed that && that.Race == Race && that.Need == Need;

		public override int GetHashCode() =>
			(Race != null ? Race.GetHashCode() : 0) * 397 ^ (Need != null ? Need.GetHashCode() : 0);
	}

	/// <summary>
	/// A need, from a <see cref="NeedModel"/> or a <see cref="RaceNeed"/>. What the game's need
	/// tooltips show (name, description, category), the good that fulfills it and the buildings
	/// it is fulfilled in, each a link, then the resolve it gives. For a species living in this
	/// settlement the numbers are the RaceNeedTooltip's: villagers with and without it, the
	/// amount available, the average, maximum and hearth bonus.
	/// </summary>
	public sealed class NeedRenderer: DetailsRenderer {
		// Labels the game keeps in its tooltip prefabs.
		private const string AffectedKey = "GameUI_RaceNeedTooltip_Affected";
		private const string UnaffectedKey = "GameUI_RaceNeedTooltip_Unaffected";
		private const string AvailableKey = "GameUI_RaceNeedTooltip_Available";
		private const string AverageKey = "GameUI_RaceResolveEffectTooltip_Average";
		private const string MaxKey = "GameUI_RaceResolveEffectTooltip_Max";
		private const string FallbackKey = "GameUI_RaceResolveEffectTooltip_FallbackMax";
		private const string ResolveKey = "GameUI_ResolveEffectTooltip_Resolve";

		public override bool Handles(object thing) => thing is NeedModel || thing is RaceNeed;

		private static NeedModel Model(object thing, out RaceModel race) {
			race = null;
			if (thing is RaceNeed pair) {
				race = pair.Race;
				return pair.Need;
			}
			return thing as NeedModel;
		}

		// A need is named by its resolve effect, which the game leaves out of no need.
		private static string NameOf(NeedModel need) =>
			need.effect != null ? need.effect.displayName.Text : null;

		public override string Name(object thing) {
			var need = Model(thing, out _);
			return need != null ? NameOf(need) : null;
		}

		public override string Title(object thing) {
			var need = Model(thing, out var race);
			if (need == null) return null;
			string name = NameOf(need);
			return race != null
				? Loc.T("tooltips.need.for_species", new { need = name, species = race.pluralName.Text })
				: name;
		}

		public override void Render(object thing, DetailsDoc doc) {
			var need = Model(thing, out var race);
			if (need == null || need.effect == null) return;

			// The game's description says what the need takes and where it is fulfilled: those words
			// are the links.
			var good = need.referenceGood;
			if (good == null && need.presentation is GoodPresentationModel shown) good = shown.good;
			var served = ServedIn(need);
			var named = new List<object>(served);
			if (good != null) named.Add(good);
			doc.Text(need.presentation != null ? Availability.Say(need.Description) : need.effect.description.Text, named);
			var linked = new HashSet<object>();
			foreach (var line in doc.Lines)
				foreach (var link in line.Links) linked.Add(link.Thing);
			// Houses, which the description names in the plural, and buildings it leaves out.
			doc.List(served.FindAll(building => !(building is HearthModel) && !linked.Contains(building)),
				buildings => buildings, building => Availability.Name(building));
			if (need.category != null)
				doc.Line(need.category.displayName.Text);

			if (SpeciesText.Present(race)) {
				RenderFor(race, need, doc);
				return;
			}

			// No species: what the need gives one villager, at a service building and at the hearth.
			doc.Fact(SpeciesText.Label(ResolveKey), SpeciesText.Signed(need.effect.GetScalledAmount()), need.effect);
			if (need.fallbackEffect != null)
				doc.Fact(SpeciesText.Label(FallbackKey),
					SpeciesText.Signed(need.fallbackEffect.GetScalledAmount()), need.fallbackEffect);
			if (GameData.InSettlement && need.presentation != null)
				doc.Fact(SpeciesText.Label(AvailableKey), need.presentation.GetAmount().ToString());
		}

		// The counters of the game's RaceNeedTooltip, in its order.
		private static void RenderFor(RaceModel race, NeedModel need, DetailsDoc doc) {
			var needs = GameMB.NeedsService;
			if (need.presentation != null)
				doc.Fact(SpeciesText.Label(AvailableKey), need.presentation.GetAmountFor(race).ToString());
			doc.Fact(SpeciesText.Label(AffectedKey), needs.CountVillagersWithFulfilled(need, race).ToString());
			doc.Fact(SpeciesText.Label(UnaffectedKey), needs.CountVillagersWithoutFulfilled(need, race).ToString());
			doc.Fact(SpeciesText.Label(AverageKey), SpeciesText.Signed(needs.GetCurrentResolveImpact(race, need)),
				new RaceResolveEffect(race, need.effect));
			doc.Fact(SpeciesText.Label(MaxKey), SpeciesText.Signed(needs.GetMaxResolveImpact(race, need)));
			doc.Fact(SpeciesText.Label(FallbackKey), need.HasFallbackEffect
				? SpeciesText.Signed(needs.GetMaxFallbackResolveImpact(race, need))
				: GameData.Text(Texts.NA),
				need.HasFallbackEffect ? new RaceResolveEffect(race, need.fallbackEffect) : null);
			// Consumption control exists only for needs the game lets the player forbid.
			if (need.canBeProhibited && need.referenceGood != null)
				doc.Line(Loc.T(needs.IsPermited(race, need) ? "tooltips.need.permitted" : "tooltips.need.prohibited"));
		}

		// Where the need is fulfilled, in the game's own order of buildings: the houses a housing
		// need names, the service buildings with a recipe for it, then any house or hearth that
		// serves it. Only buildings this copy of the game has, and that the game would name.
		private static List<BuildingModel> ServedIn(NeedModel need) {
			var found = new List<BuildingModel>();
			var settings = GameData.Settings;
			if (settings == null) return found;
			if (need.presentation is HousePresentationModel housing && housing.houses != null)
				foreach (HouseModel house in housing.houses) Add(found, house);
			if (settings.Institutions != null)
				foreach (InstitutionModel institution in settings.Institutions)
					if (institution != null && institution.recipes != null && institution.CanServe(need))
						Add(found, institution);
			if (settings.Buildings != null)
				foreach (BuildingModel building in settings.Buildings) {
					if (building is HouseModel house) {
						if (house.servedNeeds != null && Array.IndexOf(house.servedNeeds, need) >= 0) Add(found, house);
					} else if (building is HearthModel hearth) {
						if (Serves(hearth.recipes, need) || Serves(hearth.extraRecipes, need)) Add(found, hearth);
					}
				}
			return found;
		}

		private static bool Serves(HearthNeedRecipeModel[] recipes, NeedModel need) {
			if (recipes == null) return false;
			foreach (HearthNeedRecipeModel recipe in recipes)
				if (recipe != null && recipe.servedNeed == need) return true;
			return false;
		}

		private static void Add(List<BuildingModel> found, BuildingModel building) {
			if (building == null || !building.isActive || !building.HasAccessTo() || !Shown(building)) return;
			if (!found.Contains(building)) found.Add(building);
		}

		// The game's rule for naming a building as a source: some, such as the Holy Market rebuilt
		// from a haunted ruin, it names only once the settlement has one.
		private static bool Shown(BuildingModel building) {
			switch (building.sourcePreviewMode) {
				case GoodSourcePreviewMode.Never: return false;
				case GoodSourcePreviewMode.Always: return true;
				default: return GameData.InSettlement && GameMB.BuildingsService.HasAny(building);
			}
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	using ATSAccessibility.UI.Tooltips.Renderers;

	// Finders for the dev server's eval, which sees only public members.
	public static partial class DetailsDev {
		/// <summary>The need with this model name ("Biscuits", "Beaver Housing"), or the first
		/// whose model name or shown name contains the text, ignoring case.</summary>
		public static NeedModel Need(string name) {
			var needs = GameData.Settings.Needs;
			foreach (var need in needs)
				if (need.Name == name) return need;
			foreach (var need in needs)
				if (need.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return need;
			foreach (var need in needs)
				if (need.effect != null
					&& (need.DisplayName ?? "").IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return need;
			return null;
		}

		/// <summary>A need as a species has it, both found by name.</summary>
		public static RaceNeed RaceNeed(string race, string need) => new RaceNeed(Race(race), Need(need));
	}
}
#endif
