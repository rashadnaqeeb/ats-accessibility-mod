using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite.Buildings.UI.Trade;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// What an assault on the trader brought: the game's description, then its two blocks under
	/// their own headings: what was robbed (each good and each stolen perk a line with its details)
	/// and the consequences (the villagers killed, then each effect). The game draws each heading
	/// under its block and the count of the dead as a bare number beside a picture, so the blocks
	/// are declared here and not read off in the popup's order.
	/// </summary>
	public sealed class TraderAssaultResultScreen: PopupScreen<TraderAssaultResultPopup> {
		public TraderAssaultResultScreen() : base(titleKey: "economy.assault.result", close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, TraderAssaultResultPopup popup) {
			b.Text(popup.desc);

			Heading(b, popup, "GainsHeader");
			// The gains layout mixes goods and perks in the order the game shows them.
			new ViewReader(b).Read(popup.layout.transform);
			b.PopContext();

			Heading(b, popup, "CostsHeader");
			b.Line("economy:assault:killed", () => Loc.T("economy.assault.killed", new { count = popup.villagersKileldCounter.text }));
			foreach (var slot in popup.effectsRewardSlots) b.Effect(slot);
			b.PopContext();

			b.Close(popup.hideButton);
		}

		// The block's heading is a plain child of the content, in no field of the popup.
		private static void Heading(GraphBuilder b, TraderAssaultResultPopup popup, string name) {
			var header = Content(popup).Find(name);
			var text = header != null ? header.GetComponent<TMP_Text>() : null;
			b.PushContext(text != null ? text.text : null, Loc.T("common.role.list"));
		}
	}
}
