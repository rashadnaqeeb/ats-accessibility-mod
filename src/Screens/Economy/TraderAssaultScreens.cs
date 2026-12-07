using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite.Buildings.UI.Trade;
using UnityEngine;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// What an assault on the trader brought: the game's own texts in the popup's order, with each
	/// good taken, each perk stolen and each consequence as a line whose details are the good's or
	/// the effect's. The count of villagers killed is a bare number beside a picture, so it gets
	/// its words here.
	/// </summary>
	public sealed class TraderAssaultResultScreen: PopupScreen<TraderAssaultResultPopup> {
		public TraderAssaultResultScreen() : base(titleKey: "economy.assault.result", close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, TraderAssaultResultPopup popup) {
			// The counter's row: the child of the content that holds it (VillagersKilledSlot).
			Transform content = Content(popup), killed = popup.villagersKileldCounter.transform;
			while (killed.parent != null && killed.parent != content) killed = killed.parent;
			Reader(b, popup)
				.Skip(popup.hideButton)
				.At(killed, () => b.Line("economy:assault:killed", () => Loc.T("economy.assault.killed", new { count = popup.villagersKileldCounter.text })))
				.Read(Content(popup));
			b.Close(popup.hideButton);
		}
	}
}
