using System.Collections.Generic;
using ATSAccessibility.Localization;
using Eremite;
using Eremite.MapObjects;
using Eremite.Model;
using Eremite.Model.State;
using UnityEngine;
using GameSettings = Eremite.Model.Settings;

namespace ATSAccessibility.UI.Tooltips {
	/// <summary>
	/// What glades hold, as the game's glade tooltip (GladeIndicatorTooltipView.SetUpSlots) lists
	/// it: one entry per model with how many there are, in the tooltip's order: gathering
	/// deposits, ponds, geysers, ore, fertile soil, rewards, buildings, then glade events from the
	/// mildest to the worst. A glade event the game has blocked is not listed. Every place that
	/// says a glade's contents (the details page, the fogged tile, the scanner, the reveal event)
	/// takes them from here, so each thing is named by the game the same way everywhere.
	/// </summary>
	public static class GladeContents {
		/// <summary>The kinds of thing, which are also the middle part of the keys of their
		/// plural names (<c>plurals.&lt;kind&gt;.&lt;model&gt;</c>).</summary>
		public const string Deposit = "deposit", Lake = "lake", Spring = "spring", Ore = "ore", Grass = "grass",
			Reward = "reward", Building = "building", Relic = "relic";

		public sealed class Item {
			public string Kind;
			/// <summary>The game's model name; for fertile soil, "Grass".</summary>
			public string Model;
			/// <summary>The game's name of one.</summary>
			public string Name;
			public int Count;
			/// <summary>The game's model, for details: a deposit, lake, spring, ore, effect,
			/// building or relic model. Null for fertile soil.</summary>
			public object Source;
			/// <summary>For a glade event, how dangerous it is.</summary>
			public DangerLevel Danger;
			/// <summary>A road, a farm field or a decoration standing in the glade (the remains of
			/// a ruined town): listed on the details page only, not in the spoken lines.</summary>
			public bool Scenery;

			/// <summary>"Clay Deposit", "3 Clay Deposits", or "Clay Deposit x3" when the mod has
			/// no plural for it in the player's language.</summary>
			public string Text => Plurals.Name(Kind, Model, Name, Count);
		}

		/// <summary>The contents of one glade or of several together, same models counted as one.
		/// Roads, farm fields and decorations are left out unless <paramref name="scenery"/>.</summary>
		public static List<Item> Of(IEnumerable<GladeState> glades, bool scenery = false) {
			var settings = MB.Settings;
			var items = new List<Item>();
			if (settings == null) return items;
			var list = new List<GladeState>(glades);

			foreach (var glade in list)
				if (glade.deposits != null)
					foreach (ResourceDepositState deposit in glade.deposits) {
						var model = settings.GetResourceDeposit(deposit.model);
						if (model != null) Count(items, Deposit, model.Name, model.displayName.Text, model);
					}
			foreach (var glade in list)
				if (glade.lakes != null)
					foreach (LakeState lake in glade.lakes) {
						var model = settings.GetLake(lake.model);
						if (model != null) Count(items, Lake, model.Name, model.displayName.Text, model);
					}
			foreach (var glade in list)
				if (glade.springs != null)
					foreach (SpringState spring in glade.springs) {
						var model = settings.GetSpring(spring.model);
						if (model != null) Count(items, Spring, model.Name, model.displayName.Text, model);
					}
			foreach (var glade in list)
				if (glade.ore != null)
					foreach (OreState ore in glade.ore) {
						var model = settings.GetOre(ore.model);
						if (model != null) Count(items, Ore, model.Name, model.displayName.Text, model);
					}
			int grass = 0;
			foreach (var glade in list) grass += GrassOf(glade);
			if (grass > 0) items.Add(new Item { Kind = Grass, Model = "Grass", Name = GameData.Text("GameUI_GladeTooltip_Grass"), Count = grass });
			foreach (var glade in list)
				if (glade.rewards != null)
					foreach (GladeObjectState reward in glade.rewards) {
						var effect = GameData.Effect(reward.name);
						if (effect != null) Count(items, Reward, effect.Name, effect.DisplayName, effect);
					}
			foreach (var glade in list)
				if (glade.buildings != null)
					foreach (GladeObjectState building in glade.buildings) {
						var model = settings.GetBuilding(building.name);
						if (model == null) continue;
						bool isScenery = IsScenery(model);
						if (isScenery && !scenery) continue;
						Count(items, Building, model.Name, model.displayName.Text, model).Scenery = isScenery;
					}
			// Glade events, mildest first, as the tooltip orders them.
			var relics = new List<Item>();
			foreach (var glade in list)
				if (glade.relics != null)
					foreach (GladeRelicState relic in glade.relics) {
						if (relic.blocked) continue;
						var model = settings.GetRelic(relic.name);
						if (model == null) continue;
						var item = Count(relics, Relic, model.Name, model.displayName.Text, model);
						item.Danger = model.dangerLevel;
					}
			items.AddRange(StableByDanger(relics));
			return items;
		}

		/// <summary>The contents as one spoken list, or null when the glade holds nothing.</summary>
		public static string Text(IEnumerable<Item> items) {
			var parts = new List<string>();
			foreach (var item in items) parts.Add(item.Text);
			return parts.Count == 0 ? null : string.Join(", ", parts);
		}

		/// <summary>Whether a building is a ruined town's roads and ornaments rather than a building:
		/// by the game's own model kind.</summary>
		public static bool IsScenery(Eremite.Buildings.BuildingModel model)
			=> model is Eremite.Buildings.RoadModel || model is Eremite.Buildings.DecorationModel
				|| model is Eremite.Buildings.FarmfieldModel;

		/// <summary>The glade's tiles of fertile soil, which the tooltip counts.</summary>
		public static int GrassOf(GladeState glade) {
			int count = 0;
			if (glade?.fields == null) return 0;
			foreach (Vector2Int position in glade.fields) {
				var field = GameMB.MapService.GetField(position);
				if (field != null && field.Type == FieldType.Grass) count++;
			}
			return count;
		}

		private static Item Count(List<Item> items, string kind, string model, string name, object source) {
			foreach (var item in items)
				if (item.Kind == kind && item.Model == model) {
					item.Count++;
					return item;
				}
			var added = new Item { Kind = kind, Model = model, Name = name, Count = 1, Source = source };
			items.Add(added);
			return added;
		}

		// List.Sort is not stable: order by danger keeping the order of first appearance.
		private static List<Item> StableByDanger(List<Item> relics) {
			var indexed = new List<KeyValuePair<int, Item>>();
			for (int i = 0; i < relics.Count; i++) indexed.Add(new KeyValuePair<int, Item>(i, relics[i]));
			indexed.Sort((a, b) => {
				int byDanger = a.Value.Danger.CompareTo(b.Value.Danger);
				return byDanger != 0 ? byDanger : a.Key.CompareTo(b.Key);
			});
			var result = new List<Item>(relics.Count);
			foreach (var pair in indexed) result.Add(pair.Value);
			return result;
		}
	}
}
