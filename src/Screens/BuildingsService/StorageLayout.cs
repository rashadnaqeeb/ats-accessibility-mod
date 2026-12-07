using System;
using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.Screens.Buildings;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings.UI;
using Eremite.Model;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.BuildingsService {
	/// <summary>
	/// The warehouse panel: the goods, how the list is shown, the haulers' priorities and the
	/// abilities brought from the world map. The last two are tabs of the main warehouse.
	///
	/// The goods come in the two views the panel has. In both, Enter on a good switches its
	/// tracking on the HUD. In the list view Right opens the good's minimum; in the grid view
	/// Backspace is the game's right click, which opens its small editor (a screen of its own).
	/// </summary>
	internal static class StorageLayout {
		public static void Register() => BuildingSections.For<StoragePanel>((sections, panel) => {
			sections.Add(BuildingSections.Tabs, BuildingSections.Order.Tabs, "buildings.section.tabs", b => CommonSections.Tabs(b, panel.tabsPanel));
			sections.Add("goods", BuildingSections.Order.Recipes, "buildingsservice.section.goods", b => Goods(b, panel));
			sections.Add("view", BuildingSections.Order.Recipes + 20, "buildingsservice.section.view", b => View(b, panel));
			sections.Add("haulers", BuildingSections.Order.Recipes + 40, "buildingsservice.section.haulers", b => Haulers(b, panel.haulersPrioPanel), panel.haulersPrioPanel);
			sections.Add("abilities", BuildingSections.Order.Recipes + 60, "buildingsservice.section.abilities", b => Abilities(b, panel));
		});

		// ---- goods ----

		// The game lists the goods in no order a listener could use, so they are read by category,
		// in the game's own order of categories.
		private static void Goods(GraphBuilder b, StoragePanel panel) {
			var shown = panel.GetCurrentSlots()
				.Where(GraphBuilderControls.Shown)
				.GroupBy(slot => MB.Settings.GetGood(GoodOf(slot)).category)
				.OrderBy(group => group.Key.order);
			foreach (var category in shown) {
				b.PushContext(category.Key.displayName.Text, null, positions: false);
				foreach (var slot in category) {
					if (slot is StorageGoodSlot listed) ListGood(b, panel, listed);
					else if (slot is SimpleStorageGoodSlot simple) GridGood(b, panel, simple);
				}
				b.PopContext();
			}
		}

		private static Good GoodOf(BaseStorageGoodSlot slot)
			=> slot is StorageGoodSlot listed ? listed.good : ((SimpleStorageGoodSlot)slot).good;

		// A good with its amount, its minimum and whether it is tracked. The slots are dealt out
		// again by the search, so a good is known by its name.
		private static NodeVtable Describe(NodeVtable node, Func<Good> good) {
			node.Announcements = new List<NodeAnnouncement> {
				GraphNodes.LabelPart(() => Spoken.GoodName(good())),
				GraphNodes.ValuePart(() => good().amount.ToString()),
				GraphNodes.ValuePart(() => {
					int limit = GameMB.StoragePrefsService.GetActiveLimit(good().name);
					return limit > 0 ? Loc.T("buildingsservice.goods.minimum_value", new { amount = limit }) : null;
				}, live: false),
				GraphNodes.ValuePart(() => GameMB.StoragePrefsService.IsTracked(good()) ? Loc.T("buildingsservice.goods.tracked") : null, live: false),
			};
			node.OnDetails = Details.Of(() => good());
			return node;
		}

		private static void ListGood(GraphBuilder b, StoragePanel panel, StorageGoodSlot slot) {
			string key = slot.good.name;
			Func<string> name = () => Spoken.GoodName(slot.good);
			var head = ControlNodes.Toggle(slot.trackedToggle, name);
			b.BeginGroup(BuildingNodes.Id(panel, "good:" + key), Describe(head, () => slot.good));

			Func<string> minimum = () => Loc.T("buildingsservice.goods.minimum");
			b.AddItem(BuildingNodes.Id(panel, "minimum:" + key), ServiceNodes.Number(minimum, () => slot.inputField.text, slot.inputField,
				(sign, large) => Set.Text(slot.inputField, Math.Max(0, slot.GetLimit() + sign * (large ? 10 : 1)).ToString(), commit: false)));
			b.AddItem(BuildingNodes.Id(panel, "limit:" + key),
				ControlNodes.Toggle(slot.limitToggle.button, () => GameMB.StoragePrefsService.IsLimitActive(slot.good.name), () => Loc.T("buildingsservice.goods.keep")));
			b.EndGroup();
		}

		private static void GridGood(GraphBuilder b, StoragePanel panel, SimpleStorageGoodSlot slot) {
			// The editor that Backspace opens speaks for itself.
			var node = Describe(ControlNodes.Toggle(slot.toggle, () => Spoken.GoodName(slot.good)), () => slot.good);
			b.AddItem(BuildingNodes.Id(panel, "good:" + slot.good.name), node.WithRightClick(slot.button, () => null));
		}

		private static void View(GraphBuilder b, StoragePanel panel) {
			// The button of the view in use is the one the game greys out.
			b.Choice(panel.listButton, () => !panel.listButton.interactable, () => Loc.T("buildingsservice.view.list"));
			b.Choice(panel.gridButton, () => !panel.gridButton.interactable, () => Loc.T("buildingsservice.view.grid"));
			b.TextField(panel.searchBar.inputField, () => Loc.T("buildingsservice.view.search"));
			b.Button(panel.searchBar.clearButton, () => Loc.T("buildingsservice.view.clear"));
		}

		// ---- haulers ----

		// Two switches, what is carried away and what is brought, each followed by the priority of
		// every kind of building.
		private static void Haulers(GraphBuilder b, HaulersPriorityPanel panel) {
			if (!GraphBuilderControls.Shown(panel)) return;
			b.Toggle(panel.haulProductsToggle);
			Priorities(b, panel, true);
			b.Toggle(panel.haulIngredientsToggle);
			Priorities(b, panel, false);
		}

		private static void Priorities(GraphBuilder b, HaulersPriorityPanel panel, bool products) {
			foreach (var shown in panel.slots) {
				if (!GraphBuilderControls.Shown(shown) || shown.isProduct != products) continue;
				var slot = shown;
				b.AddItem(BuildingNodes.Id(panel, (products ? "product:" : "ingredient:") + slot.type),
					ServiceNodes.Number(() => slot.label.text, () => slot.input.text, slot.input,
						(sign, large) => Press.Left(sign > 0 ? slot.plusButton : slot.minusButton)));
			}
		}

		// ---- abilities ----

		private static void Abilities(GraphBuilder b, StoragePanel panel) {
			if (panel.tabsPanel.current != panel.cycleAbilitiesTab) return;
			// The panel holds no field for this part.
			var abilities = panel.GetComponentInChildren<CycleAbilitiesPanel>(false);
			if (abilities == null) return;
			foreach (var shown in abilities.slots) {
				if (!GraphBuilderControls.Shown(shown) || shown.state == null) continue;
				var slot = shown;
				ServiceLayouts.HoldEffect(b, slot.button, slot.effectSlot, () => true,
					() => GameData.Text("WorldUI_CyclePerksHUD_ChargesLeft", slot.state.charges));
			}
		}
	}
}
