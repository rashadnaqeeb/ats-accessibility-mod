using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.MapObjects;
using Eremite.Model;
using Eremite.Model.State;
using UnityEngine;
using GameSettings = Eremite.Model.Settings;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// A glade, from its <see cref="GladeState"/>: what the game's glade marker and
	/// GladeIndicatorTooltipView show. The danger, when the forest lets it be known (the marker
	/// hides it while an effect blocks danger marks); the treasure stag's timer; and what the
	/// glade holds, in the tooltip's order: gathering nodes with their charges, ponds, geysers,
	/// ore, fertile soil, rewards, buildings, then glade events from the mildest to the worst.
	/// The contents of a closed glade are known only while an effect grants glade information,
	/// exactly as the game shows them.
	/// </summary>
	public sealed class GladeRenderer: DetailsRenderer<GladeState> {
		// The marker's rule (GladeMarker.ShouldBeActive): danger marks are on unless blocked.
		private static bool DangerKnown(GladeState glade) =>
			glade.wasDiscovered || (GameData.InSettlement && GameMB.EffectsService.DangerousGladeInfo.Value);

		// The marker's rule for the contents tooltip: glade information granted and not blocked.
		private static bool ContentsKnown(GladeState glade) =>
			glade.wasDiscovered || (GameData.InSettlement
				&& GameMB.EffectsService.DangerousGladeInfo.Value && GameMB.EffectsService.GladeInfo.Value);

		protected override string Name(GladeState glade) {
			if (DangerKnown(glade)) {
				if (glade.dangerLevel >= DangerLevel.Forbidden) return GameData.Text("GameUI_ForbiddenIcon_Tooltip_Header");
				if (glade.dangerLevel >= DangerLevel.Dangerous) return GameData.Text("GameUI_DangerIcon_Tooltip_Header");
			}
			return Loc.T("tooltips.glade.name");
		}

		protected override void Render(GladeState glade, DetailsDoc doc) {
			if (!GameData.InSettlement) return;

			if (!DangerKnown(glade)) doc.Line(Loc.T("tooltips.glade.danger_unknown"));
			else if (glade.dangerLevel >= DangerLevel.Forbidden) doc.Text(GameData.Text("GameUI_ForbiddenIcon_Tooltip_Desc"));
			else if (glade.dangerLevel >= DangerLevel.Dangerous) doc.Text(GameData.Text("GameUI_DangerIcon_Tooltip_Desc"));
			else doc.Fact(Loc.T("tooltips.glade.danger"), glade.dangerLevel.Localize());

			// The treasure stag's bar on the marker (RewardChaseProgressBar).
			if (glade.hasRewardChase && !glade.wasDiscovered && DangerKnown(glade)) {
				doc.Fact(GameData.Text("GameUI_GladeIcon_RewardChase_Tooltip_Header"),
					GameData.MinSec(Mathf.Max(0f, glade.rewardChaseEnd - GameMB.GameTime)));
				doc.Text(GameData.Text("GameUI_GladeIcon_RewardChase_Tooltip_Desc"));
			}

			if (!ContentsKnown(glade)) {
				doc.Line(Loc.T("tooltips.glade.unknown"));
				return;
			}
			Contents(glade, GameData.Settings, doc);
		}

		// GladeIndicatorTooltipView.SetUpSlots: one line per model, with how many there are.
		private static void Contents(GladeState glade, GameSettings settings, DetailsDoc doc) {
			if (settings == null) return;

			var names = new List<string>();
			if (glade.deposits != null)
				foreach (ResourceDepositState deposit in glade.deposits) names.Add(deposit.model);
			foreach (var entry in Tally(names)) {
				var model = settings.GetResourceDeposit(entry.Key);
				if (model == null) continue;
				int charges = MapObjectText.FullCharges(model);
				doc.Line(Loc.T("tooltips.glade.deposit", new {
					name = Counted(entry.Value, model.displayName.Text),
					charges = GameData.Text("GameUI_ResourceTooltip_Charges", charges, charges) }), model);
			}

			names.Clear();
			if (glade.lakes != null)
				foreach (LakeState lake in glade.lakes) names.Add(lake.model);
			foreach (var entry in Tally(names)) {
				var model = settings.GetLake(entry.Key);
				if (model != null) doc.Line(Counted(entry.Value, model.displayName.Text), model);
			}

			names.Clear();
			if (glade.springs != null)
				foreach (SpringState spring in glade.springs) names.Add(spring.model);
			foreach (var entry in Tally(names)) {
				var model = settings.GetSpring(entry.Key);
				if (model != null) doc.Line(Counted(entry.Value, model.displayName.Text), model);
			}

			names.Clear();
			if (glade.ore != null)
				foreach (OreState ore in glade.ore) names.Add(ore.model);
			foreach (var entry in Tally(names)) {
				var model = settings.GetOre(entry.Key);
				if (model != null) doc.Line(Counted(entry.Value, model.displayName.Text), model);
			}

			int grass = 0;
			if (glade.fields != null)
				foreach (Vector2Int position in glade.fields) {
					var field = GameMB.MapService.GetField(position);
					if (field != null && field.Type == FieldType.Grass) grass++;
				}
			if (grass > 0) doc.Line(Counted(grass, GameData.Text("GameUI_GladeTooltip_Grass")));

			names.Clear();
			if (glade.rewards != null)
				foreach (GladeObjectState reward in glade.rewards) names.Add(reward.name);
			foreach (var entry in Tally(names)) {
				var effect = GameMB.GameModelService.GetEffect(entry.Key);
				if (effect == null) continue;
				// The tooltip writes a reward as its description, with the count beside it.
				string text = effect.Description;
				doc.Line(entry.Value > 1 ? Loc.T("tooltips.glade.times", new { text, count = entry.Value }) : text, effect);
			}

			names.Clear();
			if (glade.buildings != null)
				foreach (GladeObjectState building in glade.buildings) names.Add(building.name);
			foreach (var entry in Tally(names)) {
				var model = settings.GetBuilding(entry.Key);
				if (model != null) doc.Line(Counted(entry.Value, model.displayName.Text), model);
			}

			// Glade events in danger order. One the game has blocked is not shown. The tooltip
			// colors the dangerous ones; here the danger is said.
			names.Clear();
			if (glade.relics != null)
				foreach (GladeRelicState relic in glade.relics)
					if (!relic.blocked) names.Add(relic.name);
			var relics = new List<KeyValuePair<RelicModel, int>>();
			foreach (var entry in Tally(names)) {
				var model = settings.GetRelic(entry.Key);
				if (model == null) continue;
				int at = relics.Count;
				while (at > 0 && relics[at - 1].Key.dangerLevel > model.dangerLevel) at--;
				relics.Insert(at, new KeyValuePair<RelicModel, int>(model, entry.Value));
			}
			foreach (var entry in relics) {
				string name = Counted(entry.Value, entry.Key.displayName.Text);
				doc.Line(entry.Key.IsDangerous
					? Loc.T("tooltips.glade.event_danger", new { name, danger = entry.Key.dangerLevel.Localize() })
					: name, entry.Key);
			}
		}

		private static string Counted(int count, string name) =>
			count > 1 ? Loc.T("tooltips.amount_of", new { amount = count, name }) : name;

		// Each name once, in the order first met, with how often it occurs.
		private static List<KeyValuePair<string, int>> Tally(List<string> names) {
			var tally = new List<KeyValuePair<string, int>>();
			foreach (string name in names) {
				if (string.IsNullOrEmpty(name)) continue;
				int at = tally.FindIndex(entry => entry.Key == name);
				if (at < 0) tally.Add(new KeyValuePair<string, int>(name, 1));
				else tally[at] = new KeyValuePair<string, int>(name, tally[at].Value + 1);
			}
			return tally;
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	public static partial class DetailsDev {
		/// <summary>The glade at this place among the unopened ones, from 0. Null past the end.</summary>
		public static GladeState Glade(int index) {
			foreach (var glade in GameMB.GladesService.Glades)
				if (!glade.wasDiscovered && index-- == 0) return glade;
			return null;
		}

		/// <summary>The unopened glade at this place among the dangerous and forbidden ones.</summary>
		public static GladeState DangerousGlade(int index) {
			foreach (var glade in GameMB.GladesService.Glades)
				if (!glade.wasDiscovered && glade.dangerLevel >= DangerLevel.Dangerous && index-- == 0) return glade;
			return null;
		}

		/// <summary>The glade a map position belongs to, opened or not. Null outside any glade.</summary>
		public static GladeState GladeAt(int x, int y) {
			var position = new Vector2Int(x, y);
			foreach (var glade in GameMB.GladesService.Glades)
				if (glade.fields != null && glade.fields.Contains(position)) return glade;
			return null;
		}
	}
}
#endif
