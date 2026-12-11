using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Model;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// A good, from a <see cref="GoodModel"/>, a <see cref="Good"/> (name and amount) or a
	/// <see cref="GoodRef"/>. What the game's GoodTooltip shows (name, description, category,
	/// amount in storage, trade value), with the buildings and species the description names as
	/// links, then the goods it is made into.
	/// </summary>
	public sealed class GoodRenderer: DetailsRenderer {
		public override bool Handles(object thing) => thing is GoodModel || thing is Good || thing is GoodRef;

		/// <summary>The model and amount behind any of the three kinds. An amount of 0 means none
		/// was given.</summary>
		private static GoodModel Model(object thing, out int amount) {
			amount = 0;
			switch (thing) {
				case GoodModel model:
					return model;
				case Good good:
					amount = good.amount;
					return good.IsNone() ? null : GameData.Settings?.GetGood(good.name);
				case GoodRef goodRef:
					amount = goodRef.amount;
					return goodRef.good;
				default:
					return null;
			}
		}

		// "5 Wood" in a recipe and Wood itself are the one page.
		public override object Identity(object thing) => (object)Model(thing, out _) ?? thing;

		public override string Name(object thing) {
			var model = Model(thing, out int amount);
			if (model == null) return null;
			string name = model.displayName.Text;
			return amount > 0 ? GameData.Amount(amount, name) : name;
		}

		/// <summary>The good's description. It lists where the good is made, where it is used up and
		/// who needs it, in words: those lines link to the buildings and species they name.</summary>
		public static void Describe(GoodModel model, DetailsDoc doc) {
			var named = new List<object>();
			foreach (var building in MB.StaticRecipesService.GetSourcesFor(model.Name)) named.Add(building);
			foreach (var building in MB.StaticRecipesService.GetInstitutionsSinksFor(model.Name)) named.Add(building);
			foreach (var race in MB.StaticRecipesService.GetRacesWithNeedFor(model.Name)) named.Add(race);
			doc.Text(Availability.Say(Screens.Guidance.OperatingTexts.Good(model)), named);
		}

		public override void Render(object thing, DetailsDoc doc) {
			var model = Model(thing, out _);
			if (model == null) return;

			Describe(model, doc);
			if (model.category != null)
				doc.Line(model.category.displayName.Text);

			if (GameData.InSettlement) {
				if (model.showStorageAmount)
					doc.Fact(Loc.T("tooltips.stored"), GameMB.StorageService.GetAmount(model.Name).ToString());
				// The trend marker beside a good on the goods HUD: its average over the marker's ten minutes.
				if (model.showStorageAmount && GameMB.TrendsService.GetGoodAmount(model.Name) > 0)
					doc.Fact(Loc.T("tooltips.good.average"), GameMB.TrendsService.GetGoodAverageAmount(model.Name, 600f).ToString());
				string currency = GameData.Settings.tradeCurrency.displayName.Text;
				doc.Line(Loc.T("tooltips.good.sell_value", new {
					value = GameMB.TradeService.GetValueInCurrency(model).ToString("n2"), currency }));
				doc.Line(Loc.T("tooltips.good.buy_value", new {
					value = GameMB.TradeService.GetBuyValueInCurrency(model).ToString("n2"), currency }));
			}

			doc.List(MadeInto(model), goods => Loc.T("tooltips.good.used_for", new { goods }));
		}

		// The goods a workshop or a blight post makes from this one, in the order of the game's
		// own search by ingredient (RecipesSearchBar). Only buildings this copy of the game has.
		private static List<object> MadeInto(GoodModel model) {
			var products = new List<object>();
			var settings = GameData.Settings;
			if (settings == null) return products;
			if (settings.workshops != null)
				foreach (WorkshopModel workshop in settings.workshops)
					if (workshop != null && workshop.HasAccessTo()) AddProducts(products, workshop.recipes, model);
			if (settings.blightPosts != null)
				foreach (BlightPostModel post in settings.blightPosts)
					if (post != null && post.HasAccessTo()) AddProducts(products, post.recipes, model);
			return products;
		}

		private static void AddProducts(List<object> products, WorkshopRecipeModel[] recipes, GoodModel model) {
			if (recipes == null) return;
			foreach (WorkshopRecipeModel recipe in recipes) {
				if (recipe == null || recipe.producedGood == null || recipe.producedGood.good == null) continue;
				if (!Uses(recipe, model) || products.Contains(recipe.producedGood.good)) continue;
				products.Add(recipe.producedGood.good);
			}
		}

		private static bool Uses(WorkshopRecipeModel recipe, GoodModel model) {
			if (recipe.requiredGoods == null) return false;
			foreach (GoodsSet set in recipe.requiredGoods)
				foreach (GoodRef ingredient in set.goods)
					if (ingredient.good == model) return true;
			return false;
		}
	}
}
