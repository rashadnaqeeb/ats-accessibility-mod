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
			else doc.Fact(Loc.T("tooltips.danger"), GameData.Danger(glade.dangerLevel));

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
			foreach (var item in GladeContents.Of(new[] { glade }, scenery: true)) {
				switch (item.Kind) {
					case GladeContents.Deposit: {
						int charges = MapObjectText.FullCharges((ResourceDepositModel)item.Source);
						doc.Line(Loc.T("tooltips.glade.deposit", new {
							name = item.Text,
							charges = GameData.Text("GameUI_ResourceTooltip_Charges", charges, charges) }), item.Source);
						break;
					}
					case GladeContents.Reward: {
						// The tooltip writes a reward as its description, with the count beside it.
						string text = ((EffectModel)item.Source).Description;
						doc.Line(item.Count > 1 ? Localization.Plurals.Text("tooltips.glade.times", item.Count, new { text, count = item.Count }) : text, item.Source);
						break;
					}
					case GladeContents.Relic: {
						var model = (RelicModel)item.Source;
						// The tooltip colors the dangerous ones; here the danger is said.
						doc.Line(model.IsDangerous
							? Loc.T("tooltips.glade.event_danger", new { name = item.Text, danger = GameData.Danger(model.dangerLevel) })
							: model.IsNegative ? Loc.T("tooltips.glade.event_danger", new { name = item.Text, danger = Loc.T("tooltips.danger.threat") })
							: item.Text, model);
						break;
					}
					default:
						if (item.Source != null) doc.Line(item.Text, item.Source);
						else doc.Line(item.Text);
						break;
				}
			}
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
