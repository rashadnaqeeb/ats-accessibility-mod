using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Model;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// A good, from a <see cref="GoodModel"/>, a <see cref="Good"/> (name and amount) or a
	/// <see cref="GoodRef"/>. What the game's GoodTooltip shows (name, description, category,
	/// amount in storage, trade value), then where it is made, what it is made into and who needs
	/// it, each a link.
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

		public override string Name(object thing) {
			var model = Model(thing, out int amount);
			if (model == null) return null;
			string name = model.displayName.Text;
			return amount > 0 ? Loc.T("tooltips.amount_of", new { amount, name }) : name;
		}

		public override void Render(object thing, DetailsDoc doc) {
			var model = Model(thing, out _);
			if (model == null) return;

			doc.Text(model.Description);
			if (model.category != null)
				doc.Fact(Loc.T("tooltips.good.category"), model.category.displayName.Text);

			if (GameData.InSettlement) {
				if (model.showStorageAmount)
					doc.Fact(Loc.T("tooltips.good.stored"), GameMB.StorageService.GetAmount(model.Name).ToString());
				string currency = GameData.Settings.tradeCurrency.displayName.Text;
				doc.Line(Loc.T("tooltips.good.sell_value", new {
					value = GameMB.TradeService.GetValueInCurrency(model).ToString("n2"), currency }));
				doc.Line(Loc.T("tooltips.good.buy_value", new {
					value = GameMB.TradeService.GetBuyValueInCurrency(model).ToString("n2"), currency }));
			}

			// Where it is made: the buildings the game itself lists in the description, as links.
			foreach (var building in MB.StaticRecipesService.GetSourcesFor(model.Name)) {
				if (!model.ShouldShowAsSource(building)) continue;
				var grade = building.GetGradeOf(model);
				string name = building.displayName.Text;
				doc.Line(grade != null
					? Loc.T("tooltips.good.made_in_grade", new { building = name, grade = Icons.Stars(grade.level) })
					: Loc.T("tooltips.good.made_in", new { building = name }), building);
			}

			var products = MadeInto(model);
			if (products.Count > 0)
				doc.Line(Loc.T("tooltips.good.used_for", new { goods = Names(products) }), products.ToArray());

			var races = MB.StaticRecipesService.GetRacesWithNeedFor(model.Name);
			if (races.Count > 0) {
				var needing = new List<object>();
				foreach (var race in races) needing.Add(race);
				doc.Line(Loc.T("tooltips.good.needed_by", new { species = Names(needing) }), needing.ToArray());
			}
		}

		// The goods a workshop makes from this one, in the game's own order of workshops.
		private static List<object> MadeInto(GoodModel model) {
			var products = new List<object>();
			var workshops = GameData.Settings?.workshops;
			if (workshops == null) return products;
			foreach (WorkshopModel workshop in workshops) {
				if (workshop == null || workshop.recipes == null) continue;
				foreach (WorkshopRecipeModel recipe in workshop.recipes) {
					if (recipe == null || recipe.producedGood == null || recipe.producedGood.good == null) continue;
					if (!Uses(recipe, model) || products.Contains(recipe.producedGood.good)) continue;
					products.Add(recipe.producedGood.good);
				}
			}
			return products;
		}

		private static bool Uses(WorkshopRecipeModel recipe, GoodModel model) {
			if (recipe.requiredGoods == null) return false;
			foreach (GoodsSet set in recipe.requiredGoods)
				foreach (GoodRef ingredient in set.goods)
					if (ingredient.good == model) return true;
			return false;
		}

		private static string Names(List<object> things) {
			var names = new List<string>(things.Count);
			foreach (object thing in things) {
				string name = Details.NameOf(thing);
				if (!string.IsNullOrEmpty(name)) names.Add(name);
			}
			return string.Join(", ", names);
		}
	}
}
