using System;
using Eremite;
using Eremite.Model;
using Eremite.Serivces.StorageOperations;
using Eremite.Services;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// An entry of the trends popup, from a <see cref="StorageOperation"/>: what added to a
	/// good's stock or took from it. What the game's StorageOperationSlot shows (the amount and
	/// the name of the source) and its tooltip (label, description), with the good and the thing
	/// behind the entry as links: the building, the effect or the order.
	/// </summary>
	public sealed class StorageOperationRenderer: DetailsRenderer<StorageOperation> {
		private const string Source = "GameUI_PaymentsPopup_Label_Source";

		// The game's service names an entry through the model behind it, and throws for one
		// whose order is gone: such an entry has no name.
		protected override string Name(StorageOperation operation) =>
			GameData.InSettlement ? EffectFacts.Try(() => GameMB.StorageOperationsService.GetDisplayName(operation)) : null;

		protected override void Render(StorageOperation operation, DetailsDoc doc) {
			var settings = GameData.Settings;
			if (settings == null || !GameData.InSettlement) return;
			var service = GameMB.StorageOperationsService;

			// The slot's counter: "+5", "-3".
			if (!string.IsNullOrEmpty(operation.good) && settings.ContainsGood(operation.good)) {
				GoodModel good = settings.GetGood(operation.good);
				doc.Line(GameData.Amount(operation.amount.ToString("+0;-0"), good.displayName.Text), good);
			}
			// The game's tooltip gives a building's name as both name and label: once is enough.
			string label = EffectFacts.Try(() => service.GetLabel(operation));
			if (TextUtil.StripRichText(label) != TextUtil.StripRichText(Name(operation))) doc.Line(label);
			doc.Text(EffectFacts.Try(() => service.GetDescription(operation)));
			// The source is a link, which is what the tooltip's "click to preview" footnote
			// offers with the mouse; the footnote itself is left out.
			object behind = Behind(operation);
			if (Details.Knows(behind)) doc.Fact(GameData.Text(Source), Details.NameOf(behind), behind);
		}

		// The thing an entry is about. The game keeps one solver per type of entry, and the
		// solver's class says what the entry's owner is: a building by its id and model, an
		// effect by its model, an order by its place in the list or by its model.
		private static object Behind(StorageOperation operation) {
			var settings = GameData.Settings;
			StorageOperationSolver solver;
			try {
				// The service's own table of solvers, which its interface does not offer.
				solver = (GameMB.StorageOperationsService as StorageOperationsService)?.GetSolver(operation);
			} catch (IndexOutOfRangeException) {
				return null;
			}
			switch (solver) {
				case BuildingSolver _:
					// The building itself while it stands, as the entry's preview goes to it.
					if (GameMB.BuildingsService.HasBuilding(operation.ownerId))
						return GameMB.BuildingsService.GetBuilding(operation.ownerId);
					return !string.IsNullOrEmpty(operation.ownerModel) && settings.ContainsBuilding(operation.ownerModel)
						? settings.GetBuilding(operation.ownerModel)
						: null;
				case EffectSolver _:
					return GameData.Effect(operation.ownerModel);
				// Goods delivered for an order name its model; rewards name its place in the list.
				case OrderLogicSolver _:
					foreach (var order in GameMB.OrdersService.Orders)
						if (order != null && order.model == operation.ownerModel) return order;
					return !string.IsNullOrEmpty(operation.ownerModel) && settings.ContainsOrder(operation.ownerModel)
						? settings.GetOrder(operation.ownerModel)
						: null;
				case OrderRewardSolver _:
					var orders = GameMB.OrdersService.Orders;
					return operation.ownerId >= 0 && operation.ownerId < orders.Count ? orders[operation.ownerId] : null;
				default:
					return null;
			}
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	using Eremite;
	using Eremite.Model;

	public static partial class DetailsDev {
		/// <summary>An entry of the trends of a good (found as <see cref="Good(string)"/> finds
		/// it), from 0 for the most recent. Null when the good has no such entry.</summary>
		public static StorageOperation StorageOperation(string goodName, int index) {
			var good = Good(goodName);
			if (good == null || !GameMB.StateService.Trends.goodsOperations.TryGetValue(good.Name, out var operations)) return null;
			int at = operations.Count - 1 - index;
			return at >= 0 && at < operations.Count ? operations[at] : null;
		}
	}
}
#endif
