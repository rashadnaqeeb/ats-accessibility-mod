using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite.Buildings.UI.Trade;
using Eremite.View.HUD;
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
			// Content/VillagersKilledSlot/Counter/Text
			Transform killed = popup.villagersKileldCounter.transform.parent.parent;
			Reader(b, popup)
				.At(killed, () => b.Line("economy:assault:killed", () => Loc.T("economy.assault.killed", new { count = popup.villagersKileldCounter.text })))
				.On<GoodSlot>(slot => SlotLines.Good(b, slot))
				.On<EffectSlot>(slot => SlotLines.Effect(b, slot))
				.Read(Content(popup));
		}
	}

	/// <summary>Lines for the game's display slots, which are a picture and a number: the name of
	/// what the slot shows, with its details on Space.</summary>
	internal static class SlotLines {
		/// <summary>A good and its amount ("5 Planks").</summary>
		public static void Good(GraphBuilder b, GoodSlot slot) {
			if (!GraphBuilderControls.Shown(slot)) return;
			var node = GraphNodes.Text(() => Details.NameOf(slot.good));
			node.OnDetails = Details.Of(() => slot.good);
			b.AddItem(ControlId.Referenced(slot, "economy:good:" + slot.GetInstanceID()), node);
		}

		/// <summary>An effect: a perk, a cornerstone, a consequence.</summary>
		public static void Effect(GraphBuilder b, EffectSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.model == null) return;
			var node = GraphNodes.Text(() => slot.model.DisplayName);
			node.OnDetails = Details.Of(() => slot.model);
			b.AddItem(ControlId.Referenced(slot, "economy:effect:" + slot.GetInstanceID()), node);
		}
	}
}
