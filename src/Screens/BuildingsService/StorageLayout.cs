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
using Eremite.View.HUD;
using Eremite.View.UI;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.BuildingsService {
	/// <summary>
	/// The warehouse panel, one tab at a time: the goods and how their list is shown, the town's
	/// statistics, its global effects, the haulers' priorities and the abilities brought from the
	/// world map (the last two only in the main warehouse).
	///
	/// The goods come in the two views the panel has. In both, Enter on a good switches its
	/// tracking on the HUD. In the list view Right opens the good's minimum; in the grid view
	/// Backspace is the game's right click, which opens its small editor (a screen of its own).
	/// </summary>
	internal static class StorageLayout {
		public static void Register() => BuildingSections.For<StoragePanel>((sections, panel) => {
			sections.Add(BuildingSections.Tabs, BuildingSections.Order.Tabs, "buildings.section.tabs", b => CommonSections.Tabs(b, panel.tabsPanel));
			sections.Add("goods", BuildingSections.Order.Recipes, "buildingsservice.section.goods", b => Goods(b, panel), hintPart: panel.transform.Find("Content/Storage"));
			sections.Add("view", BuildingSections.Order.Recipes + 20, "buildingsservice.section.view", b => View(b, panel));
			if (GameData.Has("Eremite.Buildings.UI.HaulersPriorityPanel")) AddHaulers(sections, panel);
			// The panel holds no field for the parts of the tabs below.
			var town = Shown<TownStatsPanel>(panel);
			sections.Add("town", BuildingSections.Order.Recipes + 80, "buildings.section.statistics", b => Town(b, town), town);
			sections.Add("abilities", BuildingSections.Order.Recipes + 60, null, b => Abilities(b, panel), hintPart: Shown<CycleAbilitiesPanel>(panel));
		});

		private static T Shown<T>(StoragePanel panel) where T : Component => panel.GetComponentInChildren<T>(false);

		// ---- goods ----

		// The game lists the goods in no order a listener could use, so they are read by category,
		// in the game's own order of categories.
		private static void Goods(GraphBuilder b, StoragePanel panel) {
			var shown = panel.GetCurrentSlots()
				// A slot just switched on by a change of view has no good until the panel's next update.
				.Where(slot => GraphBuilderControls.Shown(slot) && !GoodOf(slot).IsNone())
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
		// again by the game, so a good is known by its name.
		private static NodeVtable Describe(NodeVtable node, Func<Good> good) {
			node.Announcements = new List<NodeAnnouncement> {
				GraphNodes.LabelPart(() => Spoken.GoodName(good())),
				// Not live: at speed an amount changes several times a second.
				GraphNodes.ValuePart(() => good().amount.ToString(), live: false),
				GraphNodes.ValuePart(() => {
					int limit = GameMB.StoragePrefsService.GetActiveLimit(good().name);
					return limit > 0 ? Loc.T("buildingsservice.goods.minimum_value", new { amount = limit }) : null;
				}, live: false),
				GraphNodes.ValuePart(() => GameMB.StoragePrefsService.IsTracked(good()) ? Loc.T("common.state.tracked") : null, live: false),
			};
			node.OnDetails = Details.Of(() => good());
			return node;
		}

		private static void ListGood(GraphBuilder b, StoragePanel panel, StorageGoodSlot slot) {
			string key = slot.good.name;
			Func<string> name = () => Spoken.GoodName(slot.good);
			var head = ControlNodes.Toggle(slot.trackedToggle, name).SaysTracked(() => GameMB.StoragePrefsService.IsTracked(slot.good));
			b.BeginGroup(BuildingNodes.Id(panel, "good:" + key), Describe(head, () => slot.good));

			Func<string> minimum = () => Loc.T("buildingsservice.goods.minimum");
			// The tutorial hides both.
			if (GraphBuilderControls.Shown(slot.inputField)) b.AddItem(BuildingNodes.Id(panel, "minimum:" + key), ServiceNodes.Number(minimum, () => slot.inputField.text, slot.inputField,
				(sign, large) => Set.Text(slot.inputField, Math.Max(0, slot.GetLimit() + sign * (large ? 10 : 1)).ToString(), commit: false)));
			if (GraphBuilderControls.Shown(slot.limitToggle)) b.AddItem(BuildingNodes.Id(panel, "limit:" + key),
				ControlNodes.Toggle(slot.limitToggle.button, () => GameMB.StoragePrefsService.IsLimitActive(slot.good.name), () => Loc.T("buildingsservice.goods.keep")));
			b.EndGroup();
		}

		private static void GridGood(GraphBuilder b, StoragePanel panel, SimpleStorageGoodSlot slot) {
			// The editor that Backspace opens speaks for itself.
			var node = Describe(ControlNodes.Toggle(slot.toggle, () => Spoken.GoodName(slot.good))
				.SaysTracked(() => GameMB.StoragePrefsService.IsTracked(slot.good)), () => slot.good);
			b.AddItem(BuildingNodes.Id(panel, "good:" + slot.good.name), node.WithRightClick(slot.button, () => null));
		}

		private static void View(GraphBuilder b, StoragePanel panel) {
			ViewButton(b, panel.listButton, () => !GameMB.StoragePrefsService.IsUsingGrid());
			ViewButton(b, panel.gridButton, () => GameMB.StoragePrefsService.IsUsingGrid());
		}

		// The game greys out the button of the view in use. That is "selected", not "disabled", and
		// Enter on it has nothing to do.
		private static void ViewButton(GraphBuilder b, Component button, Func<bool> picked) {
			var node = b.Choice(button, picked);
			node.Announcements = node.Announcements.Where(part => part.Kind != AnnouncementKinds.Enabled).ToList();
			var press = node.OnActivate;
			node.OnActivate = () => { if (!picked()) press(); };
		}

		// ---- town statistics and global effects ----

		// Both tabs are the same list: values under category headings, which are siblings in the
		// order the game shows them.
		private static void Town(GraphBuilder b, TownStatsPanel town) {
			if (!GraphBuilderControls.Shown(town)) return;
			bool open = false;
			if (town.slots.Count > 0)
				foreach (Transform child in town.slots[0].transform.parent) {
					if (!child.gameObject.activeInHierarchy) continue;
					var category = child.GetComponent<LabelCategory>();
					if (category != null) {
						if (open) b.PopContext();
						b.PushContext(category.text.text, null, positions: false);
						open = true;
						continue;
					}
					var value = child.GetComponent<LabelValueSlot>();
					if (value != null) b.Line(value, () => BuildingNodes.Fact(value.label.text, value.value.text));
				}
			if (open) b.PopContext();
		}

		// ---- haulers ----

		// Not in the demo's older game (GameData.Has).
		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
		private static void AddHaulers(SectionList sections, StoragePanel panel) {
			// The haulers' header sits under the panel's "BG" object, which no field holds.
			sections.Add("haulers", BuildingSections.Order.Recipes + 40, "buildingsservice.section.haulers", b => Haulers(b, panel.haulersPrioPanel),
				panel.haulersPrioPanel.transform.Find("BG"), panel.haulersPrioPanel);
		}

		// Two switches, what is carried away and what is brought, each followed by the priority of
		// every kind of building.
		private static void Haulers(GraphBuilder b, HaulersPriorityPanel panel) {
			if (!GraphBuilderControls.Shown(panel)) return;
			b.Toggle(panel.haulProductsToggle).WithDetails(ServiceLayouts.Help(panel));
			Priorities(b, panel, true);
			b.Toggle(panel.haulIngredientsToggle);
			Priorities(b, panel, false);
		}

		private static void Priorities(GraphBuilder b, HaulersPriorityPanel panel, bool products) {
			foreach (var shown in panel.slots) {
				if (!GraphBuilderControls.Shown(shown) || shown.isProduct != products) continue;
				var slot = shown;
				b.AddItem(BuildingNodes.Id(panel, (products ? "product:" : "ingredient:") + slot.type), Priority(slot));
			}
		}

		/// <summary>One kind of building's hauling priority, here and in the options: Left and Right
		/// press the row's buttons, with Shift ten is written into its field (the game keeps it
		/// within -99 and 99), Enter types a number.</summary>
		internal static NodeVtable Priority(HaulersPrioritySlot slot)
			=> ServiceNodes.Number(() => slot.label.text, () => slot.input.text, slot.input,
				(sign, large) => {
					var button = sign > 0 ? slot.plusButton : slot.minusButton;
					return large ? Press.CanPress(button) && Set.Text(slot.input, (slot.prio + sign * 10).ToString(), commit: false) : Press.Left(button);
				},
				// While its switch is off the game draws a blend over the row, which takes the clicks.
				() => !slot.blend.activeSelf)
				// Then the answer is the switch, as the panel shows it: "Haul Products: off".
				.WithRefusal(() => slot.blend.activeSelf ? BuildingNodes.Fact(GameData.Text(slot.isProduct
					? "GameUI_HaulersPriorityPanel_HaulProducts" : "GameUI_HaulersPriorityPanel_HaulIngredients"), Loc.T("common.value.off")) : null);

		// ---- abilities ----

		private static void Abilities(GraphBuilder b, StoragePanel panel) {
			var abilities = Shown<CycleAbilitiesPanel>(panel);
			if (abilities == null) return;
			ServiceLayouts.Header(b, abilities, "BG/Header");
			foreach (var shown in abilities.slots) {
				if (!GraphBuilderControls.Shown(shown) || shown.state == null) continue;
				var slot = shown;
				ServiceLayouts.HoldEffect(b, slot.button, slot.effectSlot, () => true,
					() => GameData.Text("WorldUI_CyclePerksHUD_ChargesLeft", slot.state.charges),
					() => slot.state.charges <= 0);
			}
		}
	}
}
