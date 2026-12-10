using System;
using ATSAccessibility.Screens.Buildings;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite.Buildings.UI;
using Eremite.MapObjects.UI;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// A resource node (herbs, berries, clay...): its name and description; the Deposit block
	/// with the charges left, what it yields and the extra goods with their chances; the
	/// Gathering block with the camps that can work it and the node's priority.
	/// </summary>
	internal sealed class DepositPanelScreen: ObjectPanelScreen<DepositPanel> {
		protected override UnityEngine.Object Current(DepositPanel panel) => panel.current;

		protected override void Build(GraphBuilder b, DepositPanel panel) {
			b.BeginStop("main");
			PanelParts.Title(b, panel.nameText, () => panel.current);
			b.Text(panel.descText);

			PanelParts.Block(b, "production", ProductionOf(panel.chargesText), () =>
				PanelParts.Production(b, panel.chargesText, panel.mainProduct, panel.extraProducts));

			// The camps and the priority share the Gathering block. Shift and Left or Right sets the
			// priority of every node of this kind, as Shift and click does.
			PanelParts.Block(b, "huts", panel.prioPanel.transform.parent, () => {
				foreach (var slot in panel.hutsSlots) PanelParts.Building(b, slot);
				CommonSections.Priority(b, panel.prioPanel);
			});
		}

		// The block holding the charges counter: Content/Production (the counter sits in its Charges row).
		internal static Transform ProductionOf(TMP_Text charges) => charges.transform.parent.parent;
	}

	/// <summary>
	/// An ore vein: its name and description; the Deposit block with the charges, the ore and
	/// the extra goods with their chances; the Gathering block with the mine.
	/// </summary>
	internal sealed class OrePanelScreen: ObjectPanelScreen<OrePanel> {
		protected override UnityEngine.Object Current(OrePanel panel) => panel.ore;

		protected override void Build(GraphBuilder b, OrePanel panel) {
			b.BeginStop("main");
			PanelParts.Title(b, panel.nameText, () => panel.ore);
			b.Text(panel.descText);

			PanelParts.Block(b, "production", DepositPanelScreen.ProductionOf(panel.chargesText), () =>
				PanelParts.Production(b, panel.chargesText, panel.mainProduct, panel.extraProducts));

			PanelParts.Block(b, "mine", panel.mineSlot.transform.parent, () => PanelParts.Building(b, panel.mineSlot));
		}
	}

	/// <summary>
	/// A geyser: its name and description; the Geyser block with its water type and the
	/// extractor that can be built on it.
	/// </summary>
	internal sealed class SpringPanelScreen: ObjectPanelScreen<SpringPanel> {
		protected override UnityEngine.Object Current(SpringPanel panel) => SpringPanel.current;

		protected override void Build(GraphBuilder b, SpringPanel panel) {
			b.BeginStop("main");
			PanelParts.Title(b, panel.nameText, () => SpringPanel.current);
			b.Text(panel.descText);

			// Content/WaterPanel: Spring/Type (the water's icon and its label), then Extractor.
			var block = panel.extractorSlot.transform.parent.parent;
			PanelParts.Block(b, "water", block, () => {
				Water(b, panel);
				PanelParts.Building(b, panel.extractorSlot);
			});
		}

		// The water type: the game shows its icon beside the label "Water Type", and names it in
		// the icon's tooltip.
		private static void Water(GraphBuilder b, SpringPanel panel) {
			var trigger = panel.waterTrigger;
			if (!GraphBuilderControls.Shown(trigger)) return;
			var label = trigger.transform.parent != null ? trigger.transform.parent.GetComponentInChildren<TMP_Text>(false) : null;
			Func<string> water = () => SpringPanel.current != null ? SpringPanel.current.Model.water.displayName.Text : null;
			if (label == null || string.IsNullOrWhiteSpace(label.text)) {
				b.Line(trigger, water).WithDetails(Details.Of(() => SpringPanel.current != null ? SpringPanel.current.Model.water.good : null));
				return;
			}
			b.Line(trigger, () => label.text).WithValue(water, live: false)
				.WithDetails(Details.Of(() => SpringPanel.current != null ? SpringPanel.current.Model.water.good : null));
		}
	}

	/// <summary>
	/// A fishing pond: its name and description; the Pond block with the charges, the fish and
	/// the extra goods with their chances; the Nets block with Retrieve Nets and the goods caught
	/// in the nets; the Gathering block with the fishing huts and the pond's priority.
	/// </summary>
	internal sealed class LakePanelScreen: ObjectPanelScreen<LakePanel> {
		protected override UnityEngine.Object Current(LakePanel panel) => panel.current;

		protected override void Build(GraphBuilder b, LakePanel panel) {
			b.BeginStop("main");
			PanelParts.Title(b, panel.nameText, () => panel.current);
			b.Text(panel.descText);

			PanelParts.Block(b, "production", DepositPanelScreen.ProductionOf(panel.chargesText), () =>
				PanelParts.Production(b, panel.chargesText, panel.mainProduct, panel.extraProducts));

			// Content/StoragePanel: Content/DeliveryButton/Button, then Content/Slots.
			PanelParts.Block(b, "nets", panel.retrieveButton.transform.parent.parent.parent, () => {
				// The button's name is the label beside it ("Retrieve Nets"). The game asks to confirm.
				b.Button(panel.retrieveButton, () => ControlLabels.RowLabel(panel.retrieveButton))
					.WithRefusal(() => panel.current != null && panel.current.State.goods.Sum() <= 0 ? Loc.T("common.press.nothing_to_collect") : null);
				foreach (var slot in panel.storageSlots) Net(b, panel, slot);
			});

			PanelParts.Block(b, "huts", panel.prioPanel.transform.parent, () => {
				foreach (var slot in panel.hutsSlots) PanelParts.Building(b, slot);
				CommonSections.Priority(b, panel.prioPanel);
			});
		}

		// One good in the nets: its amount, and its place in the order the game keeps them in.
		// The game moves a good one place earlier on Shift and click and one place later on Ctrl
		// and click; Left and Right send those clicks. The panel hands the goods out to its slots
		// again after every move, so the line follows the good, not the slot.
		private static void Net(GraphBuilder b, LakePanel panel, ReorderableStorageSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.good.IsNone()) return;
			string good = slot.good.name;
			Func<ReorderableStorageSlot> live = () => SlotOf(panel, good);
			var node = GraphNodes.Slider(
				() => {
					var now = live();
					return now != null ? Spoken.Good(now.good) : null;
				},
				() => Place(panel, good),
				(sign, large) => {
					var now = live();
					if (now == null || !Press.Left(now.button, sign < 0 ? ClickModifier.More : ClickModifier.Control)) ControlNodes.Refuse();
				});
			node.WithDetails(Details.Of(() => {
				var now = live();
				return now != null ? (object)now.good : null;
			}));
			b.AddItem(ControlId.Structural("maptools:lake:net:" + good), node);
		}

		// The shown slot holding this good now.
		private static ReorderableStorageSlot SlotOf(LakePanel panel, string good) {
			foreach (var slot in panel.storageSlots)
				if (GraphBuilderControls.Shown(slot) && slot.good.name == good) return slot;
			return null;
		}

		// "2 of 3": where the good stands among those shown.
		private static string Place(LakePanel panel, string good) {
			int index = 0, count = 0;
			foreach (var slot in panel.storageSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				count++;
				if (slot.good.name == good) index = count;
			}
			return index > 0 ? Loc.T("common.nav.position", new { index, count }) : null;
		}
	}
}
