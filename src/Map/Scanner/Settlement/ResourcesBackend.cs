using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.MapObjects;
using Eremite.Model;
using UnityEngine;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// What the land holds: trees and plants, deposits and lakes (small and large), ore and
	/// springs, and fertile soil. Nothing under the fog of an unrevealed glade is listed.
	///
	/// Fertile soil is listed as patches, not tiles: each connected stretch of free soil is one
	/// entry, named with its size, and placed on its tile nearest the cursor when landed on.
	/// </summary>
	internal sealed class ResourcesBackend: IScanBackend {
		public const string Natural = "natural";
		public const string Small = "small";
		public const string Large = "large";
		public const string Extracted = "extracted";
		public const string Soil = "soil";

		public string Name => "settlement.resources";

		private ScanEntry Entry(Vector2Int field, string sub, string name, string key, object data)
			=> new ScanEntry {
				Backend = this,
				Data = data,
				Position = SettlementScan.Pos(field),
				Category = SettlementScanner.Resources,
				Subcategory = sub,
				ItemName = name,
				Key = key,
			};

		private static string NameOf(NaturalResource resource) {
			string name = resource.Model.displayName.Text;
			return resource.State.isMarked ? MarkedName(name) : name;
		}

		private static string MarkedName(string name) => Loc.T("map.tile.marked", new { name });

		private static string SizeSub(ResourceModel model) => model.type == ResourceSize.Small ? Small : Large;

		public IEnumerable<ScanEntry> Scan() {
			var fog = SettlementScan.Fog;

			// Hundreds of trees may be marked, under a few names: each is put together once.
			var marked = new Dictionary<string, string>();
			foreach (var pair in GameMB.ResourcesService.NaturalResources) {
				var resource = pair.Value;
				if (resource == null || resource.Destroyed || resource.IsRemoved.Value || fog.Contains(pair.Key)) continue;
				string name = resource.Model.displayName.Text;
				if (resource.State.isMarked) {
					if (!marked.TryGetValue(name, out string markedName)) marked[name] = markedName = MarkedName(name);
					name = markedName;
				}
				yield return Entry(pair.Key, Natural, name, "natural:" + pair.Key.x + ":" + pair.Key.y, resource);
			}
			foreach (var pair in GameMB.DepositsService.Deposits) {
				var deposit = pair.Value;
				if (deposit == null || deposit.Destroyed || deposit.IsRemoved.Value || fog.Contains(pair.Key)) continue;
				yield return Entry(pair.Key, SizeSub(deposit.Model), deposit.Model.displayName.Text, "deposit:" + pair.Key.x + ":" + pair.Key.y, deposit);
			}
			foreach (var pair in GameMB.LakesService.Lakes) {
				var lake = pair.Value;
				if (lake == null || lake.Destroyed || lake.IsRemoved.Value || fog.Contains(pair.Key)) continue;
				yield return Entry(pair.Key, SizeSub(lake.Model), lake.Model.displayName.Text, "lake:" + pair.Key.x + ":" + pair.Key.y, lake);
			}
			// The game hides an ore vein while it is under fog or under a building.
			foreach (var pair in GameMB.OreService.Ore) {
				var ore = pair.Value;
				if (ore == null || ore.Destroyed || !ore.ActiveSelf || fog.Contains(pair.Key) || UnderNature(ore)) continue;
				yield return Entry(pair.Key, Extracted, ore.Model.displayName.Text, "ore:" + pair.Key.x + ":" + pair.Key.y, ore);
			}
			// A spring with an extractor on it is that building now.
			foreach (var pair in GameMB.SpringsService.Springs) {
				var spring = pair.Value;
				if (spring == null || spring.Destroyed || spring.State.extractor != 0 || fog.Contains(pair.Key)) continue;
				yield return Entry(pair.Key, Extracted, spring.Model.displayName.Text, "spring:" + pair.Key.x + ":" + pair.Key.y, spring);
			}

			foreach (var patch in SoilPatches(fog)) {
				var first = patch[0]; // the lowest row, then the lowest column: the scan order
				var entry = Entry(first, Soil, SoilName(patch.Count), "soil:" + first.x + ":" + first.y, patch);
				entry.NearestTo = SettlementScan.NearestOf(patch);
				yield return entry;
			}
		}

		// A vein can spawn under a tree or a deposit, which hides it from sight and keeps a mine
		// off it until the tree is cut (OreService.HasAvailableOre). The game only switches it off
		// under a building.
		private static bool UnderNature(Ore ore) {
			var on = GameMB.MapService.GetObjectOn(ore.Field);
			return on != null && !(on is Eremite.View.Field) && !(on is Ore) && !(on is Building) && !on.Destroyed;
		}

		private static string SoilName(int tiles)
			=> Localization.Plurals.Text("scanner.settlement.soil.tiles", tiles,
				new { name = Loc.T("map.tile.ground.grass"), count = tiles });

		// Free fertile soil: grass with no building on it, not under fog.
		private static bool IsFreeSoil(Vector2Int position, HashSet<Vector2Int> fog) {
			var map = GameMB.MapService;
			if (!map.InBounds(position) || fog.Contains(position)) return false;
			var field = map.GetField(position);
			if (field == null || field.Type != FieldType.Grass) return false;
			return !(map.GetObjectOn(position) is Building);
		}

		private static readonly Vector2Int[] Neighbours = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

		// The connected stretches of free soil, each a list of tiles starting with its first in
		// scan order.
		private static List<List<Vector2Int>> SoilPatches(HashSet<Vector2Int> fog) {
			var patches = new List<List<Vector2Int>>();
			var fields = GameMB.MapService.Fields;
			var seen = new HashSet<Vector2Int>();
			var queue = new Queue<Vector2Int>();
			for (int y = 0; y < fields.height; y++) {
				for (int x = 0; x < fields.width; x++) {
					var start = new Vector2Int(x, y);
					if (seen.Contains(start) || !IsFreeSoil(start, fog)) continue;
					var patch = new List<Vector2Int>();
					seen.Add(start);
					queue.Enqueue(start);
					while (queue.Count > 0) {
						var tile = queue.Dequeue();
						patch.Add(tile);
						foreach (var step in Neighbours) {
							var next = tile + step;
							if (seen.Contains(next) || !IsFreeSoil(next, fog)) continue;
							seen.Add(next);
							queue.Enqueue(next);
						}
					}
					patches.Add(patch);
				}
			}
			return patches;
		}

		public bool Validate(ScanEntry entry, ScanPos? cursor) {
			var fog = SettlementScan.Fog;
			var field = SettlementScan.Field(entry.Position);
			switch (entry.Data) {
				case NaturalResource resource:
					return !resource.Destroyed && !resource.IsRemoved.Value
						&& GameMB.ResourcesService.NaturalResources.TryGetValue(field, out var liveResource) && ReferenceEquals(liveResource, resource);
				case ResourceDeposit deposit: return !deposit.Destroyed && !deposit.IsRemoved.Value;
				case Lake lake: return !lake.Destroyed && !lake.IsRemoved.Value;
				case Ore ore: return !ore.Destroyed && ore.ActiveSelf && !UnderNature(ore);
				case Spring spring: return !spring.Destroyed && spring.State.extractor == 0;
				case List<Vector2Int> patch: {
					// What is left of the patch, and its tile nearest the cursor.
					var left = patch.FindAll(tile => IsFreeSoil(tile, fog));
					if (left.Count == 0) return false;
					var from = cursor != null ? SettlementScan.Field(cursor.Value) : field;
					entry.Position = SettlementScan.Pos(SettlementScan.Nearest(left, from));
					return true;
				}
				default: return false;
			}
		}

		public string FormatName(ScanEntry entry) {
			switch (entry.Data) {
				case NaturalResource resource: return NameOf(resource);
				case ResourceDeposit deposit: return deposit.Model.displayName.Text;
				case Lake lake: return lake.Model.displayName.Text;
				case Ore ore: return ore.Model.displayName.Text;
				case Spring spring: return spring.Model.displayName.Text;
				case List<Vector2Int> patch: {
					// The name counts the patch's tiles: those still free now, as Validate has it.
					var fog = SettlementScan.Fog;
					int left = patch.FindAll(tile => IsFreeSoil(tile, fog)).Count;
					return left > 0 ? SoilName(left) : entry.ItemName;
				}
				default: return entry.ItemName;
			}
		}
	}
}
