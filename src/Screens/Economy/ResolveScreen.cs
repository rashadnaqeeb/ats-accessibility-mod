using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.View.HUD.Resolve;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// The resolve window: a read-only table. A row is a need; its cells are the amount available,
	/// then how many villagers have the need fulfilled and how many do not, in all and per species.
	/// The numbers are the popup's own texts. Nothing found in the game's code opens this window
	/// except its button, which may not be in the game's interface any more.
	/// </summary>
	public sealed class ResolveScreen: PopupScreen<ResolvePopup> {
		public ResolveScreen() : base(titleKey: "economy.resolve.title", close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, ResolvePopup popup) {
			var races = GameMB.RacesService.Races;
			var columns = new List<string> {
				Loc.T("economy.resolve.available"), Loc.T("economy.resolve.all_with"), Loc.T("economy.resolve.all_without"),
			};
			foreach (var race in races) {
				columns.Add(Loc.T("economy.resolve.with", new { species = race.pluralName.Text }));
				columns.Add(Loc.T("economy.resolve.without", new { species = race.pluralName.Text }));
			}

			b.BeginStop("needs");
			var sheet = new GraphSheet(b, "economy:resolve:").Region(Loc.T("economy.resolve.needs"), columns.ToArray());
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var need = slot.family.referenceNeed;
				var cells = new List<Func<string>> { () => slot.amountText.text, () => slot.positiveSumText.text, () => slot.negativeSumText.text };
				for (int i = 0; i < races.Length; i++) {
					int at = i;
					cells.Add(() => slot.positiveAmountSlots[at].text);
					cells.Add(() => slot.negativeAmountSlots[at].text);
				}
				var name = GraphNodes.Text(() => need.DisplayName)
					.WithValue(() => Loc.T("economy.resolve.total", new { with = slot.positiveSumText.text, without = slot.negativeSumText.text }))
					.WithDetails(Details.Of(need));
				sheet.Row(name, slot.family, cells.ToArray());
			}
			sheet.Finish();

			b.BeginStop("buttons");
			b.Button(popup.hideButton, () => ControlLabels.Of(popup.hideButton) ?? Loc.T("common.action.close"));
		}
	}
}
