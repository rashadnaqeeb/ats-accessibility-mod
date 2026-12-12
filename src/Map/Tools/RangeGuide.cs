using System;
using System.Collections.Generic;
using System.Globalization;
using Eremite;
using Eremite.Buildings;
using Eremite.MapObjects;
using Eremite.Model;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// The range guide (D). On a building: what it reaches. Gatherers and camps name the resources
	/// in range, fishing huts the lakes, farms the soil, a hearth the buildings that count for it,
	/// houses and institutions the hearths they stand in, producers their suppliers and the nearest
	/// warehouse. On a resource or a grass tile: which of the player's buildings reach it. While
	/// placing or moving, the same for the ghost where it stands.
	///
	/// Every range check is the game's own (ResourcesService.InDistance, Hearth.IsInRange,
	/// Farm.GetAreaSize, StorageService.InDistance). Only the distances used to order results and
	/// the spoken ways are computed here. Everything is read live on each press.
	/// </summary>
	internal static class RangeGuide {
		public const string ActionKey = "settlement.tools.range";

		public static void RegisterInput() {
			SettlementMap.Keys.Register(ActionKey, "maptools.bind.range", OnKey).AddBinding(Key.D);
		}

		// D on the bare map: the building under the cursor, else the reverse guide for the tile.
		private static void OnKey() {
			if (!SettlementMap.Loaded) return;
			var tile = SettlementMap.Cursor.Tile;
			if (tile == null) return;
			var building = tile.VisibleBuilding;
			MapToolsRegistration.Say(building != null ? ForBuilding(building) : ForTile(tile));
		}

		/// <summary>What a placed building reaches.</summary>
		public static string ForBuilding(Building building) {
			switch (building) {
				case Camp camp: return CampText(camp);
				case GathererHut hut: return DepositsText(hut);
				case FishingHut hut: return LakesText(hut);
				case Hearth hearth: return HearthText(hearth);
				case Farm farm: return FarmText(farm);
				case Farmfield field: return FarmsReaching(field.Field);
				case House _:
				case Institution _:
				case Decoration _:
					return HearthConnection(building);
				case Relic relic: return UI.Tooltips.Renderers.Blast.Of(relic) ?? Loc.T("maptools.range.no_info"); // ruins and glade events
				case ProductionBuilding _: return SupplyText(building, preview: false);
				default: return Loc.T("maptools.range.no_info");
			}
		}

		/// <summary>What a building being placed or moved would reach where its ghost stands.
		/// <paramref name="ghost"/> is the game's live placement object, off the grid, with its
		/// field, rotation and size already where the player's cursor is.</summary>
		public static string ForPlacement(Building ghost, Verdict verdict) {
			if (!verdict.Fits) {
				string reason = Footprint.Reason(verdict);
				if ((verdict.Why == Refusal.NeedsOre || verdict.Why == Refusal.NeedsSpring)
					&& Footprint.NearestFit(ghost, SettlementMap.Cursor.Position, out var spot))
					return Loc.T("maptools.range.nearest_fit", new { reason, way = WayTo(spot) });
				return reason;
			}
			switch (ghost) {
				case Camp camp: return CampText(camp);
				case GathererHut hut: return DepositsText(hut);
				case FishingHut hut: return LakesText(hut);
				case Hearth hearth:
					// The game's own range, with the effects that widen it.
					return Localization.Plurals.Text("maptools.range.hearth_range", Mathf.RoundToInt(hearth.GetRange()),
						new { range = hearth.GetRange().ToString("0.#", CultureInfo.CurrentCulture) });
				case Farm farm: return FarmText(farm);
				case House _:
				case Institution _:
				case Decoration _:
					return HearthConnection(ghost);
				default: return SupplyText(ghost, preview: true);
			}
		}

		/// <summary>The reverse guide: which of the player's finished buildings reach this tile's
		/// resource, or, on grass, which farms work it.</summary>
		public static string ForTile(TileInfo tile) {
			if (tile.Hidden) return Loc.T("maptools.range.nothing");
			switch (tile.Object) {
				case NaturalResource resource: return CampsReaching(resource);
				case ResourceDeposit deposit: return HutsReaching(deposit);
				case Lake lake: return FishingHutsReaching(lake);
				case null:
					if (tile.Field.Type == FieldType.Grass) return FarmsReaching(tile.Position);
					return Loc.T("maptools.range.nothing");
				default: return Loc.T("maptools.range.nothing");
			}
		}

		// ---- gatherers: what is in range ----

		// Resources a camp can cut, grouped by the resource's name (Lush Tree, Mushrooms), with a
		// count and the way to the closest. The range is the game's ResourcesService.InDistance.
		private static string CampText(Camp camp) {
			var groups = new Groups();
			var available = GameMB.ResourcesService.AvailableResources;
			foreach (string good in CampGoods(camp)) {
				if (!available.TryGetValue(good, out var list)) continue;
				foreach (var resource in list) {
					if (resource == null || !GameMB.ResourcesService.InDistance(camp, resource)) continue;
					float distance = Nearest(camp, resource.Field, resource.Size, out var nearest);
					groups.Add(null, null, resource.Model.displayName.Text, distance, WayTo(nearest));
				}
			}
			return groups.Count == 0 ? Loc.T("maptools.range.no_resources") : groups.Text();
		}

		// Deposits a gatherers' hut can work: in the game's range and of a grade its recipe reaches.
		private static string DepositsText(GathererHut hut) {
			var groups = new Groups();
			var available = GameMB.DepositsService.AvailableDeposits;
			foreach (var recipe in HutRecipes(hut)) {
				if (!available.TryGetValue(recipe.GetProducedGood(), out var list)) continue;
				foreach (var deposit in list) {
					if (deposit == null || !deposit.IsRecipeGoodEnough(recipe)) continue;
					if (!GameMB.DepositsService.InDistance(hut, deposit)) continue;
					float distance = Nearest(hut, deposit.Field, deposit.Size, out var nearest);
					groups.Add("deposit", deposit.Model.Name, deposit.Model.displayName.Text, distance, WayTo(nearest));
				}
			}
			return groups.Count == 0 ? Loc.T("maptools.range.no_deposits") : groups.Text();
		}

		// Lakes a fishing hut can fish: in the game's range and of a grade its recipe reaches.
		private static string LakesText(FishingHut hut) {
			var groups = new Groups();
			var available = GameMB.LakesService.AvailableLakes;
			foreach (var recipe in HutRecipes(hut)) {
				if (!available.TryGetValue(recipe.GetProducedGood(), out var list)) continue;
				foreach (var lake in list) {
					if (lake == null || !lake.IsRecipeGoodEnough(recipe)) continue;
					if (!GameMB.LakesService.InDistance(hut, lake)) continue;
					float distance = Nearest(hut, lake.Field, lake.Size, out var nearest);
					groups.Add("lake", lake.Model.Name, lake.Model.displayName.Text, distance, WayTo(nearest));
				}
			}
			return groups.Count == 0 ? Loc.T("maptools.range.no_lakes") : groups.Text();
		}

		// The goods a camp's recipes gather, each once. The building's own recipe list, so recipes
		// added by effects count; a ghost has it too (BuildingCreator gives every building its state).
		private static List<string> CampGoods(Camp camp) {
			var goods = new List<string>();
			foreach (var state in camp.state.recipes) {
				string good = camp.GetRecipeModel(state).RefGood;
				if (!goods.Contains(good)) goods.Add(good);
			}
			return goods;
		}

		private static IEnumerable<GathererHutRecipeModel> HutRecipes(GathererHut hut) {
			foreach (var state in hut.state.recipes) yield return hut.GetRecipeModel(state);
		}

		private static IEnumerable<FishingHutRecipeModel> HutRecipes(FishingHut hut) {
			foreach (var state in hut.state.recipes) yield return hut.GetRecipeModel(state);
		}

		// ---- the reverse guide: who reaches this resource ----

		private static string CampsReaching(NaturalResource resource) {
			var matches = new Matches();
			string good = resource.Model.RefGoodName;
			foreach (var camp in GameMB.BuildingsService.Camps.Values) {
				if (camp == null || !camp.IsFinished() || !CampGoods(camp).Contains(good)) continue;
				if (!GameMB.ResourcesService.InDistance(camp, resource)) continue;
				matches.Add(camp, Nearest(camp, resource.Field, resource.Size, out _));
			}
			return matches.Text("maptools.range.no_buildings");
		}

		private static string HutsReaching(ResourceDeposit deposit) {
			var matches = new Matches();
			string good = deposit.Model.GoodName;
			foreach (var hut in GameMB.BuildingsService.GathererHuts.Values) {
				if (hut == null || !hut.IsFinished()) continue;
				bool works = false;
				foreach (var recipe in HutRecipes(hut))
					if (recipe.GetProducedGood() == good && deposit.IsRecipeGoodEnough(recipe)) { works = true; break; }
				if (!works || !GameMB.DepositsService.InDistance(hut, deposit)) continue;
				matches.Add(hut, Nearest(hut, deposit.Field, deposit.Size, out _));
			}
			return matches.Text("maptools.range.no_buildings");
		}

		private static string FishingHutsReaching(Lake lake) {
			var matches = new Matches();
			string good = lake.Model.GoodName;
			foreach (var hut in GameMB.BuildingsService.FishingHuts.Values) {
				if (hut == null || !hut.IsFinished()) continue;
				bool works = false;
				foreach (var recipe in HutRecipes(hut))
					if (recipe.GetProducedGood() == good && lake.IsRecipeGoodEnough(recipe)) { works = true; break; }
				if (!works || !GameMB.LakesService.InDistance(hut, lake)) continue;
				matches.Add(hut, Nearest(hut, lake.Field, lake.Size, out _));
			}
			return matches.Text("maptools.range.no_buildings");
		}

		// Finished farms whose work area holds the tile. The area is the game's own (Farm.AreaRect,
		// built from GetAreaSize, which adds the meta bonus).
		private static string FarmsReaching(Vector2Int tile) {
			var matches = new Matches();
			foreach (var farm in GameMB.BuildingsService.Farms.Values) {
				if (farm == null || !farm.IsFinished() || !farm.AreaRect.Contains(tile)) continue;
				matches.Add(farm, Nearest(farm, tile, Vector2Int.one, out _));
			}
			return matches.Text("maptools.range.no_farms");
		}

		// ---- hearth ----

		// What counts for the hearth's level: finished houses, institutions and decorations whose
		// every tile is in its range (the game's Hearth.IsInRange). Houses as the villagers living in
		// them, which the level counts (HubsController.CountPopulationFor), out of the places they have. Decorations as the hearth's
		// level counts them: points of each type ("4 Comfort"), a decoration's points its size
		// (HubsController.CountDecorationsFor); one with no type counts for nothing.
		private static string HearthText(Hearth hearth) {
			var service = GameMB.BuildingsService;
			int houses = 0, residents = 0, capacity = 0, institutions = 0;
			var points = new Dictionary<DecorationTier, int>();
			foreach (var house in service.Houses.Values)
				if (house != null && house.IsFinished() && hearth.IsInRange(house)) {
					houses++;
					residents += house.state.residents.Count;
					capacity += house.GetHousingPlaces();
				}
			foreach (var institution in service.Institutions.Values)
				if (institution != null && institution.IsFinished() && hearth.IsInRange(institution)) institutions++;
			foreach (var decoration in service.Decorations.Values) {
				if (decoration == null || !decoration.IsFinished() || !decoration.model.hasDecorationTier
					|| decoration.model.tier == null || !hearth.IsInRange(decoration)) continue;
				points.TryGetValue(decoration.model.tier, out int sum);
				points[decoration.model.tier] = sum + decoration.model.decorationScore;
			}
			if (houses == 0 && institutions == 0 && points.Count == 0) return Loc.T("maptools.range.no_buildings");

			var parts = new List<string>(3 + points.Count);
			if (houses > 0) parts.Add(Loc.T("maptools.range.housed", new { residents, capacity }));
			if (institutions > 0) parts.Add(Localization.Plurals.Text("maptools.range.institutions", institutions, new { count = institutions }));
			var tiers = new List<DecorationTier>(points.Keys);
			tiers.Sort((x, y) => x.Order.CompareTo(y.Order));
			foreach (var tier in tiers)
				parts.Add(Loc.T("maptools.range.decoration_points", new { count = points[tier], tier = tier.displayName.Text }));
			return string.Join(", ", parts);
		}

		// The hearths a house, institution or decoration stands in, with the way to each. The game's
		// Hearth.IsInRange(IMapObject) checks every tile the building covers, so it works on a ghost.
		private static string HearthConnection(Building building) {
			var hearths = new List<string>();
			foreach (var hearth in GameMB.BuildingsService.Hearths.Values) {
				if (hearth == null || hearth == building || !hearth.IsFinished() || !hearth.IsInRange(building)) continue;
				hearths.Add(Loc.T("maptools.range.reach", new { name = hearth.DisplayName, way = WayTo(CentreTile(hearth)) }));
			}
			return hearths.Count == 0 ? Loc.T("maptools.range.not_in_hearth_range")
				: Loc.T("maptools.range.connected", new { hearths = string.Join("; ", hearths) });
		}

		// ---- farm ----

		// Grass in the farm's work area: tiles already holding a farm field, and free fertile soil.
		// The area is the game's own walk (Building.ExecuteInBuildingArea with Farm.GetAreaSize),
		// which works for a ghost as well. Unrevealed glades are skipped.
		private static string FarmText(Farm farm) {
			int fields = 0, soil = 0;
			var map = GameMB.MapService;
			farm.ExecuteInBuildingArea(farm.GetAreaSize(), position => {
				if (GameMB.GladesService.IsGlade(position)) return;
				var field = map.GetField(position);
				if (field == null || field.Type != FieldType.Grass) return;
				if (map.GetObjectOn(position) is Farmfield) fields++;
				else if (map.IsFieldEmpty(position)) soil++;
			});
			if (fields == 0 && soil == 0) return Loc.T("maptools.range.no_fertile_soil");
			var parts = new List<string>(2);
			if (fields > 0) parts.Add(Localization.Plurals.Text("maptools.range.farm_fields", fields, new { count = fields }));
			if (soil > 0) parts.Add(Loc.T("maptools.range.fertile_soil", new { count = soil }));
			return string.Join(", ", parts);
		}

		// ---- producers ----

		// Who nearby can supply the building's inputs, then the nearest warehouse. A placed building
		// asks for the ingredients of its active recipes as set; a ghost for every ingredient its
		// recipes could use.
		private static string SupplyText(Building building, bool preview) {
			var parts = new List<string>(2);
			bool hasEntrance = building.entrance != null;
			if (hasEntrance) {
				var inputs = Inputs(building, preview);
				if (inputs.Count > 0) parts.Add(SuppliersText(building, inputs));
			}
			var storage = hasEntrance ? NearestStorage(building) : null;
			if (storage != null)
				parts.Add(Loc.T("maptools.range.storage",
					new { name = storage.DisplayName, way = WayTo(EntranceTile(storage)) }));
			else if (preview)
				parts.Add(Loc.T("maptools.range.no_storage"));
			return parts.Count == 0 ? Loc.T("maptools.range.no_info") : string.Join(", ", parts);
		}

		private static List<GoodModel> Inputs(Building building, bool preview) {
			var inputs = new List<GoodModel>();
			if (!(building is IWorkshop workshop) || workshop.Recipes == null) return inputs;
			foreach (var recipe in workshop.Recipes) {
				if (recipe == null || recipe.ingredients == null || (!preview && !recipe.active)) continue;
				foreach (var set in recipe.ingredients) {
					if (set == null) continue;
					foreach (var ingredient in set) {
						if (ingredient == null || (!preview && !ingredient.allowed)) continue;
						var good = MB.Settings.GetGood(ingredient.good.name);
						if (good != null && !inputs.Contains(good)) inputs.Add(good);
					}
				}
			}
			return inputs;
		}

		// Suppliers are the buildings whose own storage the workers may take from: the game's local
		// storages (StorageService.LocalStorages) within its local storage distance
		// (StorageService.InDistance), whose owner can actually put out the good. Grouped by the
		// owner's name, with the goods it gives and the way to the closest of that name.
		private static string SuppliersText(Building building, List<GoodModel> inputs) {
			var names = new List<string>();
			var goods = new List<List<string>>();
			var distances = new List<float>();
			var ways = new List<string>();
			foreach (var good in inputs) {
				foreach (var storage in GameMB.StorageService.LocalStorages.Values) {
					var owner = storage?.Owner;
					if (owner == null || owner == building || !owner.IsFinished() || owner.entrance == null) continue;
					if (!GameMB.StorageService.InDistance(storage, building)) continue;
					if (!Supplies(owner, good)) continue;
					string name = owner.DisplayName;
					float distance = Vector2.Distance(building.EntranceCenter, owner.EntranceCenter);
					int at = names.IndexOf(name);
					if (at < 0) {
						names.Add(name);
						goods.Add(new List<string>());
						distances.Add(float.MaxValue);
						ways.Add(null);
						at = names.Count - 1;
					}
					string goodName = good.displayName.Text;
					if (!goods[at].Contains(goodName)) goods[at].Add(goodName);
					if (distance < distances[at]) {
						distances[at] = distance;
						ways[at] = WayTo(EntranceTile(owner));
					}
				}
			}
			if (names.Count == 0) return Loc.T("maptools.range.no_suppliers");
			var entries = new List<string>(names.Count);
			for (int i = 0; i < names.Count; i++)
				entries.Add(Loc.T("maptools.range.supplier", new { name = names[i], goods = string.Join(", ", goods[i]), way = ways[i] }));
			return Loc.T("maptools.range.nearby", new { suppliers = string.Join("; ", entries) });
		}

		// Whether a finished building puts out a good now, not only could: a gatherer needs a
		// resource of it in range, a workshop an active recipe for it.
		private static bool Supplies(Building owner, GoodModel good) {
			if (!owner.IsSourceOf(good)) return false;
			switch (owner) {
				case Camp camp: {
					if (!CampGoods(camp).Contains(good.Name)) return false;
					if (!GameMB.ResourcesService.AvailableResources.TryGetValue(good.Name, out var list)) return false;
					foreach (var resource in list)
						if (resource != null && GameMB.ResourcesService.InDistance(camp, resource)) return true;
					return false;
				}
				case GathererHut hut: {
					if (!GameMB.DepositsService.AvailableDeposits.TryGetValue(good.Name, out var list)) return false;
					foreach (var deposit in list)
						if (deposit != null && GameMB.DepositsService.InDistance(hut, deposit)) return true;
					return false;
				}
				case FishingHut hut: {
					if (!GameMB.LakesService.AvailableLakes.TryGetValue(good.Name, out var list)) return false;
					foreach (var lake in list)
						if (lake != null && GameMB.LakesService.InDistance(hut, lake)) return true;
					return false;
				}
				case Workshop workshop: {
					foreach (var recipe in workshop.state.recipes)
						if (recipe != null && recipe.active && recipe.productName == good.Name) return true;
					return false;
				}
				default: return true;
			}
		}

		// The finished warehouse nearest the building's entrance, entrance to entrance, as the game
		// measures it in StorageService.GetLocalStorageWith. Not the building itself.
		private static Storage NearestStorage(Building building) {
			Storage best = null;
			float bestDistance = float.MaxValue;
			foreach (var storage in GameMB.BuildingsService.Storages.Values) {
				if (storage == null || storage == building || !storage.IsFinished() || storage.entrance == null) continue;
				float distance = Vector2.Distance(storage.EntranceCenter, building.EntranceCenter);
				if (distance < bestDistance) {
					best = storage;
					bestDistance = distance;
				}
			}
			return best;
		}

		// ---- distances and ways ----

		// The distance the game measures from a building to the nearest tile of an object (its
		// InDistance checks: the building's centre less half a tile, to each tile's corner), and
		// that tile. Used only to order results and to say the way.
		private static float Nearest(Building building, Vector2Int field, Vector2Int size, out Vector2Int nearest) {
			var centre = new Vector2(building.Center.x, building.Center.z) - Constants.FieldCenter;
			float best = float.MaxValue;
			nearest = field;
			for (int x = field.x; x < field.x + size.x; x++) {
				for (int y = field.y; y < field.y + size.y; y++) {
					float distance = Vector2.Distance(centre, new Vector2(x, y));
					if (distance < best) {
						best = distance;
						nearest = new Vector2Int(x, y);
					}
				}
			}
			return best;
		}

		// The tile under a building's centre: always one of its own tiles.
		private static Vector2Int CentreTile(Building building) {
			var centre = building.Center;
			return new Vector2Int(Mathf.FloorToInt(centre.x), Mathf.FloorToInt(centre.z));
		}

		// The tile E names as the building's entrance, or the one the game measures to for a
		// building that shows none.
		private static Vector2Int EntranceTile(Building building) {
			if (Footprint.Approach(building, out var tile, out _)) return tile;
			var entrance = building.EntranceCenter;
			return new Vector2Int(Mathf.FloorToInt(entrance.x), Mathf.FloorToInt(entrance.y));
		}

		// The way to a tile, always from the cursor, where the player stands: the same frame of
		// reference as the scanner's directions. "3e, 5n", or "here".
		private static string WayTo(Vector2Int to) => Tools.Way.Between(SettlementMap.Cursor.Position, to);

		// Resources in range grouped by name, in the order first met: count and the closest.
		private sealed class Groups {
			private readonly List<string> _names = new List<string>();
			private readonly List<(string kind, string model)> _models = new List<(string, string)>();
			private readonly List<int> _counts = new List<int>();
			private readonly List<float> _closest = new List<float>();
			private readonly List<string> _ways = new List<string>();

			public int Count => _names.Count;

			public void Add(string kind, string model, string name, float distance, string way) {
				int at = _names.IndexOf(name);
				if (at < 0) {
					_names.Add(name);
					_models.Add((kind, model));
					_counts.Add(1);
					_closest.Add(distance);
					_ways.Add(way);
					return;
				}
				_counts[at]++;
				if (distance < _closest[at]) {
					_closest[at] = distance;
					_ways[at] = way;
				}
			}

			public string Text() {
				var parts = new List<string>(_names.Count);
				for (int i = 0; i < _names.Count; i++)
					parts.Add(Loc.T("maptools.range.resource", new { items = Items(i), way = _ways[i] }));
				return string.Join(". ", parts);
			}

			// "3 Clay Nodes (Large)". Trees have no plural in the tables.
			private string Items(int i) {
				string name = _names[i];
				int count = _counts[i];
				var (kind, model) = _models[i];
				if (kind != null && Localization.Plurals.Has(kind, model))
					return Localization.Plurals.Counted(kind, model, name, count, count.ToString());
				if (Localization.LocalizationManager.Language != "en") return Loc.T("tooltips.fact", new { label = name, value = count });
				return count + " " + name + (count != 1 && name.EndsWith(" Tree", System.StringComparison.Ordinal) ? "s" : "");
			}
		}

		// Buildings that reach a tile, nearest first, each with the way from the tile to it.
		private sealed class Matches {
			private readonly List<(float distance, string text)> _items = new List<(float, string)>();

			public void Add(Building building, float distance)
				=> _items.Add((distance, Loc.T("maptools.range.reach",
					new { name = building.DisplayName, way = WayTo(CentreTile(building)) })));

			public string Text(string noneTextKey) {
				if (_items.Count == 0) return Loc.T(noneTextKey);
				_items.Sort((a, b) => a.distance.CompareTo(b.distance));
				var parts = new List<string>(_items.Count);
				foreach (var item in _items) parts.Add(item.text);
				return string.Join(". ", parts);
			}
		}
	}
}
