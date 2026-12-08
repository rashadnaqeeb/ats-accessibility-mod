using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.MapObjects;
using Eremite.Model;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// Whether the settlement could make a blueprint's recipes, reckoned afresh when asked. The
	/// game shows nothing for it; the old mod did.
	///
	/// A recipe cannot be produced when one of its ingredient slots has no good the settlement can
	/// get: none in storage, none that came in lately from anywhere, none the land gives (trees,
	/// deposits, lakes, ore, crops, rainwater) and none its workshops, with the blueprint's own
	/// recipes, could make from those. Whatever is in doubt counts as obtainable: a wrong "cannot
	/// produce" is worse than none. Trade to come is not counted.
	/// </summary>
	internal static class Producible {
		/// <summary>The goods the settlement can get once it has this workshop.</summary>
		public static HashSet<string> With(WorkshopModel candidate) {
			var goods = new HashSet<string>();
			Stored(goods);
			Land(goods);

			var recipes = new List<WorkshopRecipeModel>();
			Note(recipes, candidate);
			foreach (WorkshopModel workshop in GameData.Settings.workshops)
				if (workshop != null && workshop != candidate && GameMB.GameContentService.IsUnlocked(workshop)) Note(recipes, workshop);
			foreach (Workshop workshop in GameMB.BuildingsService.Workshops.Values) Note(recipes, workshop.model);

			// Every good made can be the ingredient of another: again until nothing is added.
			bool added = true;
			while (added) {
				added = false;
				foreach (WorkshopRecipeModel recipe in recipes)
					if (recipe.producedGood?.good != null && !goods.Contains(recipe.producedGood.Name) && Can(recipe, goods))
						added |= goods.Add(recipe.producedGood.Name);
			}
			return goods;
		}

		public static bool Can(WorkshopRecipeModel recipe, HashSet<string> goods) {
			if (recipe.requiredGoods == null) return true;
			foreach (GoodsSet slot in recipe.requiredGoods) {
				if (slot?.goods == null || slot.goods.Length == 0) continue;
				bool any = false;
				foreach (GoodRef option in slot.goods)
					if (option?.good != null && goods.Contains(option.Name)) { any = true; break; }
				if (!any) return false;
			}
			return true;
		}

		private static void Note(List<WorkshopRecipeModel> recipes, WorkshopModel workshop) {
			if (workshop == null) return;
			foreach (object recipe in Recipes.Of(workshop))
				if (recipe is WorkshopRecipeModel made && !recipes.Contains(made)) recipes.Add(made);
		}

		private static void Stored(HashSet<string> goods) {
			var storage = GameMB.StorageService.GetStorage();
			foreach (GoodModel good in GameData.Settings.Goods)
				if (good != null && storage.GetAmount(good.Name) > 0) goods.Add(good.Name);
			// What came in over the minutes the trends window remembers, from any source: a
			// cornerstone that pays in goods, a trade route, a good used up as fast as it is made.
			foreach (var history in GameMB.StateService.Trends.goodsOperations)
				foreach (StorageOperation operation in history.Value)
					if (operation.amount > 0) { goods.Add(history.Key); break; }
		}

		private static void Land(HashSet<string> goods) {
			var biome = GameMB.Biome;
			foreach (GoodModel good in biome.GetTreesGoods()) Add(goods, good);
			// Gathering nodes, lakes and ore.
			foreach (GoodModel good in biome.GetDepositsGoods()) Add(goods, good);
			foreach (var level in biome.gladesDeposits.levels)
				foreach (var chance in level.chances) Extras(goods, chance.deposit);
			foreach (ResourceDeposit deposit in GameMB.DepositsService.Deposits.Values) Extras(goods, deposit.Model);
			foreach (Lake lake in GameMB.LakesService.Lakes.Values) Extras(goods, lake.Model);

			bool soil = !GameMB.FitnessService.NoGrassOnMap();
			foreach (BuildingModel building in GameData.Settings.Buildings) {
				bool counts = building is FarmModel ? soil : building is CollectorModel || building is RainCatcherModel || building is BlightPostModel;
				// A mine's recipes have by-products its ore does not name.
				if (building is MineModel mine && mine.recipes != null)
					foreach (MineRecipeModel recipe in mine.recipes) {
						if (recipe?.extraProduction == null) continue;
						foreach (GoodRefChance extra in recipe.extraProduction) Add(goods, extra?.good);
					}
				if (!counts) continue;
				// The model's own list: asking the game for a building's recipes makes it set up a list
				// for one it has not met yet.
				foreach (RecipeModel recipe in Recipes.Static(building) ?? System.Array.Empty<RecipeModel>()) Add(goods, Recipes.Product(recipe, out _));
			}
			foreach (WaterModel water in GameData.Settings.Waters) Add(goods, water?.good);
		}

		private static void Extras(HashSet<string> goods, ResourceModel node) {
			if (node == null) return;
			Add(goods, node.production?.good);
			if (node.extraProduction == null) return;
			foreach (GoodRefChance extra in node.extraProduction) Add(goods, extra?.good);
		}

		private static void Add(HashSet<string> goods, GoodModel good) {
			if (good != null) goods.Add(good.Name);
		}
	}
}
