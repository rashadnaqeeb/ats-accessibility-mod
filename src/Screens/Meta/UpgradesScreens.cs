using System.Linq;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.View;
using Eremite.WorldMap;
using Eremite.WorldMap.UI;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// The citadel's upgrades (the game's CapitalUpgradePopup). Tab stops:
	///
	/// - the citadel's other windows, then the currencies the player owns (the strip on top);
	/// - the structures, as a tree, where focus starts. A structure says how many of its upgrades are owned and how
	///   many can be bought now; Right opens its upgrades, lowest level first. An upgrade reads its
	///   level, what it gives, and its state: owned, its price, what it still needs.
	/// - the preview, while an upgrade is picked: its rewards in full, and Buy.
	/// - Close.
	///
	/// Enter on an upgrade picks it and lands on Buy; Enter there buys it and lands back on the
	/// upgrade.
	/// </summary>
	public sealed class CapitalUpgradesScreen: PopupScreen<CapitalUpgradePopup> {
		public CapitalUpgradesScreen() : base(titleKey: "meta.upgrades.title", close: p => p.closeButton) { }

		public override object InitialFocusStop => "structures";

		protected override void Build(GraphBuilder b, CapitalUpgradePopup popup) {
			b.TopMenu<CapitalUpgradesPopupButton>(popup);
			var preview = popup.GetComponentInChildren<CapitalUpgradePreview>(false);

			b.BeginStop("structures");
			foreach (var structure in popup.slots) {
				if (!GraphBuilderControls.Shown(structure)) continue;
				var id = ControlNodes.Id(structure);
				b.BeginGroup(id, GraphNodes.Group(() => structure.structure.displayName.Text)
					.WithValue(() => Count(structure))
					.WithDetails(Details.OfText(() => structure.structure.displayName.Text, () => structure.structure.GetDesc())));
				if (b.IsExpanded(id))
					foreach (var slot in structure.slots)
						b.Button(slot.button, () => Level(slot))
							.WithValue(() => MetaParts.Rewards(slot.model))
							.WithValue(() => State(slot))
							.WithDetails(Details.Of(() => slot.model))
							.Previewing(slot.button, preview);
				b.EndGroup();
			}

			MetaParts.Preview(b, preview, upgrade => Slot(popup, upgrade));
			b.BeginStop("buttons");
			b.Close(popup.closeButton);
		}

		private static string Level(CapitalUpgradeSlot slot)
			=> GameData.Text("WorldUI_CapitalStructure_Level", System.Array.IndexOf(slot.structure.upgrades, slot.model) + 1);

		private static string Count(StructureUpgradeSlot structure) {
			var upgrades = structure.slots.Where(s => s.ActiveSelf).ToList();
			int ready = upgrades.Count(s => s.model.HasAccessTo() && !s.IsUnlocked() && WorldMB.CapitalService.CanBeBought(s.structure, s.model));
			return Spoken.Join(
				Loc.T("meta.upgrades.owned_of", new { owned = upgrades.Count(s => s.model.HasAccessTo() && s.IsUnlocked()), total = upgrades.Count }),
				ready > 0 ? Loc.T("meta.upgrades.ready", new { count = ready }) : null);
		}

		// An upgrade's state, in the order the game asks: the DLC it belongs to, owned,
		// the citadel level it needs, the upgrades before it, the price.
		private static string State(CapitalUpgradeSlot slot) {
			if (!slot.model.HasAccessTo()) return MB.DLCsService.GetLockedHeaderText(slot.model.dlc);
			if (slot.IsUnlocked()) return Loc.T("meta.upgrades.owned");
			string price = MetaParts.Currencies(slot.priceSlots);
			if (!WorldMB.CapitalService.CanUnlockUpgradesFromLevel(slot.model.requiredLevel))
				return Spoken.Join(price, GameData.Text("WorldUI_CapitalPanel_RequredLevel", slot.model.requiredLevel));
			if (!WorldMB.CapitalService.IsReached(slot.structure, slot.model)) return Spoken.Join(price, Loc.T("meta.upgrades.previous"));
			return MB.MetaEconomyService.Have(slot.model.price) ? price : Spoken.Join(price, Loc.T("meta.upgrades.unaffordable"));
		}

		private static UnityEngine.Component Slot(CapitalUpgradePopup popup, CapitalUpgradeModel upgrade)
			=> popup.slots.SelectMany(s => s.slots).FirstOrDefault(s => s.ActiveSelf && s.model == upgrade)?.button;
	}

	/// <summary>
	/// The Queen's Hand trial's upgrades (the game's IronmanUpgradePopup): the upgrades on offer
	/// for the current pick, the core upgrades that are always there, the preview with Buy while one is
	/// picked, the upgrades owned. Before them the strip of windows and currencies. Buying an offered upgrade brings the next pick.
	/// </summary>
	public sealed class IronmanUpgradesScreen: PopupScreen<IronmanUpgradePopup> {
		public IronmanUpgradesScreen() : base(titleKey: "meta.upgrades.title", close: p => p.closeButton) { }

		public override object InitialFocusStop => "picks";

		protected override void Build(GraphBuilder b, IronmanUpgradePopup popup) {
			b.TopMenu<CapitalUpgradesPopupButton>(popup);
			var preview = popup.GetComponentInChildren<CapitalUpgradePreview>(false);

			b.BeginStop("picks").PushContext(popup.picksHeader.text, Loc.T("common.role.list"));
			foreach (var slot in popup.pickSlots) Upgrade(b, slot, preview);
			if (popup.maxContent.activeSelf) b.Line("picks:max", () => Spoken.Texts(popup.maxContent.transform));
			b.PopContext();

			b.BeginStop("core").PushContext(Loc.T("meta.ironman.core"), Loc.T("common.role.list"));
			foreach (var slot in popup.coreSlots) Upgrade(b, slot, preview);
			b.PopContext();

			MetaParts.Preview(b, preview, upgrade =>
				popup.coreSlots.FirstOrDefault(s => s.ActiveSelf && s.model == upgrade)?.button
				?? popup.pickSlots.FirstOrDefault(s => s.ActiveSelf)?.button);

			b.BeginStop("unlocked").PushContext(Loc.T("meta.ironman.unlocked"), Loc.T("common.role.list"));
			foreach (var slot in popup.unlockedSlots)
				b.Button(slot.button, () => slot.model.ironmanDisplayName.Text)
					.WithValue(() => MetaParts.Rewards(slot.model))
					.WithDetails(Details.Of(() => slot.model))
					.Previewing(slot.button, preview);
			b.PopContext();

			b.BeginStop("buttons");
			b.Close(popup.closeButton);
		}

		private static void Upgrade(GraphBuilder b, IronmanUpgradeSlot slot, CapitalUpgradePreview preview)
			=> b.Button(slot.button, () => slot.nameText.text)
				.WithValue(() => MetaParts.Rewards(slot.model))
				.WithValue(() => slot.IsUnlocked() ? Loc.T("meta.upgrades.owned")
					: Spoken.Join(MetaParts.Currencies(slot.priceSlots),
						MB.IronmanService.CanAfford(slot.model) ? null : Loc.T("meta.upgrades.unaffordable")))
				.WithDetails(Details.Of(() => slot.model))
				.Previewing(slot.button, preview);
	}
}
