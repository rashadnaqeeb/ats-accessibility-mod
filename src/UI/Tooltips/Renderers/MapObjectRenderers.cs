using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.MapObjects;
using Eremite.Model;
using Eremite.View;
using UnityEngine;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// A tree, from the live <see cref="NaturalResource"/> or its <see cref="NaturalResourceModel"/>:
	/// what the game's NaturalResourceTooltip shows. Charges left, description, the product, the
	/// extra products with their chances, and the camps that cut it.
	/// </summary>
	public sealed class NaturalResourceRenderer: DetailsRenderer {
		public override bool Handles(object thing) => thing is NaturalResource || thing is NaturalResourceModel;

		private static NaturalResourceModel Model(object thing) =>
			thing is NaturalResource live ? live.Model : thing as NaturalResourceModel;

		public override string Name(object thing) {
			var model = Model(thing);
			return model != null ? model.displayName.Text : null;
		}

		public override void Render(object thing, DetailsDoc doc) => Write(thing, doc, quick: false);

		public override void Quick(object thing, DetailsDoc doc) {
			Write(thing, doc, quick: true);
			var model = Model(thing);
			if (model != null) doc.Text(model.description.Text);
		}

		private static void Write(object thing, DetailsDoc doc, bool quick) {
			var model = Model(thing);
			if (model == null) return;
			var live = thing as NaturalResource;
			MapObjectText.Charges(doc, live != null && live.State != null ? live.State.chargesLeft : model.charges, model.charges);
			if (!quick) doc.Text(model.description.Text);
			MapObjectText.Produces(doc, model.production);
			MapObjectText.Extras(doc, model.extraProduction);
			if (GameData.InSettlement && model.refGood != null
				&& GameMB.ResourcesService.CampsMatrix.TryGetValue(model.RefGoodName, out List<CampModel> camps))
				MapObjectText.Sources(doc, camps);
		}
	}

	/// <summary>
	/// A gathering node or a fishing pond, from the live <see cref="ResourceDeposit"/> or
	/// <see cref="Lake"/> or their model (<see cref="ResourceDepositModel"/>, <see cref="LakeModel"/>):
	/// what the game's ResourceDepositTooltip and LakeTooltip show. Charges, for a pond the catch
	/// waiting in its net, the description with the recipe grade it asks for, the product, the
	/// extras, and the huts that work it.
	/// </summary>
	public sealed class ResourceNodeRenderer: DetailsRenderer {
		public override bool Handles(object thing) => thing is ResourceDeposit || thing is Lake || thing is ResourceModel;

		private static ResourceModel Model(object thing) {
			switch (thing) {
				case ResourceDeposit deposit: return deposit.Model;
				case Lake lake: return lake.Model;
				default: return thing as ResourceModel;
			}
		}

		public override string Name(object thing) {
			var model = Model(thing);
			return model != null ? model.displayName.Text : null;
		}

		public override void Render(object thing, DetailsDoc doc) => Write(thing, doc, quick: false);

		public override void Quick(object thing, DetailsDoc doc) {
			Write(thing, doc, quick: true);
			var model = Model(thing);
			if (model != null) doc.Text(model.Description);
		}

		private static void Write(object thing, DetailsDoc doc, bool quick) {
			var model = Model(thing);
			if (model == null) return;

			// A node the fog still covers has no charges of its own yet: the game fills them in
			// when the glade opens, so until then it has what a fresh one would have.
			int full = MapObjectText.FullCharges(model);
			if (thing is ResourceDeposit deposit && deposit.State != null && deposit.State.isAvailable)
				MapObjectText.Charges(doc, deposit.State.chargesLeft, deposit.State.maxCharges);
			else if (thing is Lake pond && pond.State != null && pond.State.isAvailable)
				MapObjectText.Charges(doc, pond.State.chargesLeft, pond.State.maxCharges);
			else
				MapObjectText.Charges(doc, full, full);

			if (thing is ResourceDeposit worked && worked.State != null) MapObjectText.Priority(doc, worked.State.prio);
			if (thing is Lake lake && lake.State != null) {
				MapObjectText.Priority(doc, lake.State.prio);
				Net(doc, lake.State.goods);
			}
			if (!quick) doc.Text(model.Description);
			MapObjectText.Produces(doc, model.production);
			MapObjectText.Extras(doc, model.extraProduction);

			if (!GameData.InSettlement) return;
			if (model is ResourceDepositModel depositModel) {
				if (GameMB.DepositsService.HutsMatrix.TryGetValue(depositModel, out List<GathererHutModel> huts))
					MapObjectText.Sources(doc, huts);
			} else if (model is LakeModel lakeModel) {
				if (GameMB.LakesService.HutsMatrix.TryGetValue(lakeModel, out List<FishingHutModel> huts))
					MapObjectText.Sources(doc, huts);
			}
		}

		// The catch in the pond's net, which the game's LakePanel lists under "Nets". It reaches
		// a warehouse only when the pond is empty or the net is pulled.
		private static void Net(DetailsDoc doc, LockedGoodsCollection net) {
			if (net == null || net.goods == null) return;
			var caught = new List<Good>();
			foreach (var entry in net.goods)
				if (entry.Value > 0) caught.Add(new Good(entry.Key, entry.Value));
			doc.List(GameData.Text("GameUI_LakePanel_Nets_Header"), caught);
		}
	}

	/// <summary>
	/// An ore vein, from the live <see cref="Ore"/> or its <see cref="OreModel"/>: what the game's
	/// OreTooltip shows. Charges as the tooltip counts them, description, the product, the
	/// extras, and the mines that dig it.
	/// </summary>
	public sealed class OreRenderer: DetailsRenderer {
		public override bool Handles(object thing) => thing is Ore || thing is OreModel;

		private static OreModel Model(object thing) => thing is Ore live ? live.Model : thing as OreModel;

		public override string Name(object thing) {
			var model = Model(thing);
			return model != null ? model.displayName.Text : null;
		}

		public override void Render(object thing, DetailsDoc doc) => Write(thing, doc, quick: false);

		public override void Quick(object thing, DetailsDoc doc) {
			Write(thing, doc, quick: true);
			var model = Model(thing);
			if (model != null) doc.Text(model.description.Text);
		}

		private static void Write(object thing, DetailsDoc doc, bool quick) {
			var model = Model(thing);
			if (model == null) return;
			Charges(doc, thing as Ore, model);
			if (!quick) doc.Text(model.description.Text);
			MapObjectText.Produces(doc, model.displayProduct);
			MapObjectText.Extras(doc, model.displayExtraProducts);
			if (GameData.InSettlement && model.refGood != null && model.refGood.good != null
				&& GameMB.OreService.MinesMatrix.TryGetValue(model.refGood.Name, out List<MineModel> mines))
				MapObjectText.Sources(doc, mines);
		}

		// The tooltip's own sums: the first level alone until mine upgrades are unlocked in the
		// citadel, every level with its extra charges after that.
		private static void Charges(DetailsDoc doc, Ore live, OreModel model) {
			if (model.mainCharges == null || model.mainCharges.Length == 0) return;
			bool upgrades = MB.MetaController != null && MB.MetaServices != null && MB.MetaPerksService.AreMineUpgradesUnlocked();
			int max = upgrades ? Sum(model.mainCharges) + Sum(model.extraChargesLevels) : model.mainCharges[0];
			int left = max;
			if (live != null && live.State != null && live.State.mainCharges != null && live.State.mainCharges.Length > 0)
				left = upgrades ? Sum(live.State.mainCharges) + Sum(model.extraChargesLevels) : live.State.mainCharges[0];
			doc.Line(GameData.Text("GameUI_ResourceTooltip_BaseCharges", left, max));
		}

		private static int Sum(int[] values) {
			int sum = 0;
			if (values != null)
				foreach (int value in values) sum += value;
			return sum;
		}
	}

	/// <summary>
	/// A geyser, from the live <see cref="Spring"/> or its <see cref="SpringModel"/>: the name and
	/// description the game's tooltip shows, with the water it gives. A geyser never runs dry.
	/// </summary>
	public sealed class SpringRenderer: DetailsRenderer {
		public override bool Handles(object thing) => thing is Spring || thing is SpringModel;

		private static SpringModel Model(object thing) => thing is Spring live ? live.Model : thing as SpringModel;

		public override string Name(object thing) {
			var model = Model(thing);
			return model != null ? model.displayName.Text : null;
		}

		public override void Render(object thing, DetailsDoc doc) => Write(thing, doc, quick: false);

		public override void Quick(object thing, DetailsDoc doc) {
			Write(thing, doc, quick: true);
			var model = Model(thing);
			if (model != null) doc.Text(model.description.Text);
		}

		private static void Write(object thing, DetailsDoc doc, bool quick) {
			var model = Model(thing);
			if (model == null) return;
			doc.Line(GameData.Text("GameUI_ResourceTooltip_Charges_Unlimited"));
			if (!quick) doc.Text(model.description.Text);
			if (model.water != null)
				doc.Line(Loc.T("tooltips.mapobject.produces", new { good = model.water.displayName.Text }), model.water.good);
		}
	}

	/// <summary>
	/// Open grass, from the map's <see cref="Field"/>: the game's FieldTooltip, which speaks only
	/// for fertile soil outside the fog. Any other field has nothing to say and no details.
	/// </summary>
	public sealed class GrassFieldRenderer: DetailsRenderer {
		public override bool Handles(object thing) => thing is Field field && Config(field) != null;

		// The grass tooltip's texts when the game would show it on this field, or null.
		private static Eremite.Model.Configs.FieldTooltipConfig Config(Field field) {
			if (field.state == null || field.Type != FieldType.Grass) return null;
			if (!GameData.InSettlement || GameMB.GladesService.IsGlade(field.Pos)) return null;
			return GameData.Settings?.tooltipsConfig?.grassConfig;
		}

		public override string Name(object thing) => Config((Field)thing)?.header.Text;

		public override void Render(object thing, DetailsDoc doc) {
			var config = Config((Field)thing);
			if (config != null) doc.Text(config.description.Text);
		}
	}

	/// <summary>The lines the map objects share.</summary>
	internal static class MapObjectText {
		/// <summary>"3/5 charges", in the game's words.</summary>
		internal static void Charges(DetailsDoc doc, int left, int max) =>
			doc.Line(GameData.Text("GameUI_ResourceTooltip_Charges", left, max));

		/// <summary>The priority the player gave a node or a construction site, when it has one.</summary>
		internal static void Priority(DetailsDoc doc, int priority) {
			if (priority != 0) doc.Line(Loc.T("maptools.priority.set", new { value = Map.Tools.MapPriority.Format(priority) }));
		}

		/// <summary>The charges a fresh node of this model has: a gathering node gets the
		/// settlement's bonus for its size, as <see cref="ResourceDeposit"/> counts it; a pond
		/// gets none.</summary>
		internal static int FullCharges(ResourceModel model) {
			if (model is ResourceDepositModel && GameData.InSettlement)
				return Mathf.Max(1, model.charges + GameMB.EffectsService.GetRawDepositsChargesBonus(model.type));
			return model.charges;
		}

		/// <summary>The main product with its amount, linked to the good.</summary>
		internal static void Produces(DetailsDoc doc, GoodRef production) {
			if (production == null || production.good == null) return;
			doc.Line(Loc.T("tooltips.mapobject.produces", new { good = Details.NameOf(production) }), production);
		}

		/// <summary>Each extra product with its chance, as the tooltip's chance slots show.</summary>
		internal static void Extras(DetailsDoc doc, GoodRefChance[] extras) {
			if (extras == null) return;
			foreach (GoodRefChance extra in extras) {
				if (extra == null || extra.good == null) continue;
				string good = extra.amount > 0
					? GameData.Amount(extra.amount, extra.DisplayName)
					: extra.DisplayName;
				doc.Line(Loc.T("tooltips.mapobject.extra", new {
					chance = MB.TextsService.GetPercentage(extra.chance.RoundToPerc()), good }), extra.good);
			}
		}

		/// <summary>"Gathered via: ...", each building linked. The tooltip colors a building the
		/// settlement has no blueprint for; here it is said.</summary>
		internal static void Sources<T>(DetailsDoc doc, List<T> buildings) where T: BuildingModel {
			if (buildings == null || buildings.Count == 0) return;
			var owned = GameMB.GameContentService.Buildings.Value;
			doc.List(buildings, names => GameData.Text("GameUI_ResourceTooltip_Sources", names),
				building => owned != null && owned.Contains(building)
					? building.displayName.Text
					: Loc.T("tooltips.mapobject.no_blueprint", new { building = building.displayName.Text }));
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	public static partial class DetailsDev {
		/// <summary>The tree at this place in the game's list, from 0. Null past the end.</summary>
		public static Eremite.MapObjects.NaturalResource Tree(int index) =>
			Nth(GameMB.ResourcesService.NaturalResources.Values, index, tree => tree.State.isAvailable);

		/// <summary>The gathering node at this place among the revealed ones, from 0; among all
		/// of them when no revealed one is there.</summary>
		public static Eremite.MapObjects.ResourceDeposit Deposit(int index) =>
			Nth(GameMB.DepositsService.Deposits.Values, index, deposit => deposit.State.isAvailable);

		/// <summary>The fishing pond at this place among the revealed ones, from 0.</summary>
		public static Eremite.MapObjects.Lake Lake(int index) =>
			Nth(GameMB.LakesService.Lakes.Values, index, lake => lake.State.isAvailable);

		/// <summary>The ore vein at this place among those outside the fog, from 0.</summary>
		public static Eremite.MapObjects.Ore Ore(int index) =>
			Nth(GameMB.OreService.Ore.Values, index, ore => !GameMB.GladesService.IsGlade(ore.Field));

		/// <summary>The geyser at this place among the revealed ones, from 0.</summary>
		public static Eremite.MapObjects.Spring Spring(int index) =>
			Nth(GameMB.SpringsService.Springs.Values, index, spring => spring.State.isAvailable);

		/// <summary>The map field at a position, for the grass tooltip.</summary>
		public static Eremite.View.Field FieldAt(int x, int y) => GameMB.MapService.GetField(x, y);

		/// <summary>The first open grass field, or null.</summary>
		public static Eremite.View.Field Grass() {
			foreach (var glade in GameMB.GladesService.Glades) {
				if (!glade.wasDiscovered) continue;
				foreach (var position in glade.fields) {
					var field = GameMB.MapService.GetField(position);
					if (field != null && field.Type == Eremite.Model.FieldType.Grass) return field;
				}
			}
			return null;
		}

		// A map object can sit on several fields and so several times in the game's table:
		// each is counted once. Those that pass the test come first.
		private static T Nth<T>(IEnumerable<T> all, int index, System.Func<T, bool> preferred) where T: class {
			var seen = new HashSet<T>();
			var first = new List<T>();
			var rest = new List<T>();
			foreach (T item in all) {
				if (item == null || !seen.Add(item)) continue;
				(preferred(item) ? first : rest).Add(item);
			}
			first.AddRange(rest);
			return index >= 0 && index < first.Count ? first[index] : null;
		}
	}
}
#endif
