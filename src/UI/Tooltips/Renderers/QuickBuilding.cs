using System.Collections.Generic;
using ATSAccessibility.UI.Controls;
using Eremite;
using Eremite.Buildings;
using Eremite.Model;
using UnityEngine;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// A building of the settlement at a glance, for the map's quick info key: how it is doing now,
	/// the most pressing first, then what it is for. Its workers are the W key's. Its full page is <see cref="BuildingRenderer"/>.
	/// </summary>
	internal static class QuickBuilding {
		public static void Write(Building building, DetailsDoc doc) {
			foreach (string problem in Map.Scanner.AttentionBackend.ProblemsOf(building)) doc.Line(problem);
			if (!building.BuildingState.finished) {
				BuildingRenderer.Construction(building, doc, missingOnly: true);
				return;
			}
			switch (building) {
				case Hearth hearth: Fire(hearth, doc); break;
				case House house:
					doc.Line(GameData.Text("GameUI_HousePanel_ResidentsCounter", house.state.residents.Count, house.GetHousingPlaces()));
					break;
				case Extractor extractor: Water(extractor.GetWaterType(), doc); break;
				case RainCatcher catcher: Water(catcher.GetCurrentWaterType(), doc); break;
				case TradingPost _:
					var visit = GameMB.TradeService.GetCurrentMainVisit();
					if (visit != null) TraderRenderer.Quick(visit, doc);
					break;
			}
			BuildingRenderer.Standing(building, doc);
			Products(building as ProductionBuilding, doc);
			doc.Text(building.BuildingModel.Description);
		}

		private static void Fire(Hearth hearth, DetailsDoc doc) {
			if (!hearth.IsFireOn())
				doc.Line(Spoken.Join(Loc.T("buildingscivic.hearth.fire.none"), Loc.T("buildingscivic.hearth.fire.out")));
			else
				doc.Line(Loc.T("buildingscivic.hearth.fire", new {
					percent = Mathf.RoundToInt(hearth.state.burningTimeLeft / hearth.model.maxBurningTime * 100f),
					time = GameData.MinSec(hearth.state.burningTimeLeft / GameMB.EffectsService.GetFuelRate()),
				}));
			// The sacrifices burning now, each with its level.
			foreach (var state in hearth.state.sacrificeRecipes) {
				if (hearth.GetEffectLevel(state) <= 0) continue;
				var recipe = hearth.GetModel(state);
				string level = SacrificeLevel(hearth, state, recipe);
				if (!hearth.HaveGoodsFor(state)) level = Spoken.Join(level, Loc.T("buildings.cost.lacking"));
				doc.Fact(recipe.goodPerMin.good.displayName.Text, level);
			}
		}

		/// <summary>"2 of 3, 30 per minute": a sacrifice's level and what all its stacks burn together.</summary>
		internal static string SacrificeLevel(Hearth hearth, HearthSacrificeState state, HearthSacrificeRecipeModel recipe) {
			int level = hearth.GetEffectLevel(state);
			int max = hearth.GetMaxLevelFor(state);
			if (level == 0) return Loc.T("common.amount.of", new { amount = level, max });
			return Loc.T("buildingscivic.hearth.sacrifice.level", new {
				level, max,
				amount = Mathf.RoundToInt(level * recipe.goodPerMin.amount / GameMB.EffectsService.GetHearthSacraficeRate()),
			});
		}

		private static void Water(WaterModel water, DetailsDoc doc) {
			if (water == null) return;
			doc.Fact(water.displayName.Text, Loc.T("settlement.status.tank", new {
				amount = GameMB.RainpunkService.CountWaterLeft(water), capacity = GameMB.RainpunkService.CountTanksCapacity(water) }));
		}

		// What waits in the building's own storage.
		private static void Products(ProductionBuilding building, DetailsDoc doc) {
			var held = building != null && building.ProductionStorage != null ? building.ProductionStorage.Goods : null;
			if (held == null || held.goods == null) return;
			var goods = new List<Good>();
			foreach (var entry in held.goods)
				if (entry.Value > 0) goods.Add(new Good(entry.Key, entry.Value));
			doc.List(Loc.T("buildings.section.storage"), goods);
		}
	}
}
