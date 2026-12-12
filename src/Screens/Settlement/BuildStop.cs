using System;
using System.Collections.Generic;
using ATSAccessibility.Map;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings;
using Eremite.Model;
using Eremite.View.HUD;
using Eremite.View.HUD.Construction;
using UnityEngine;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// The HUD's construction stop: the game's menu, as a tree. A group per category (the
	/// menu's own shown category buttons), and under it the buildings the game lists there, in the
	/// game's order. Typing a name finds a building in any category, closed ones too.
	///
	/// A building reads its name, what it costs and how many stand already; one the game will not
	/// let the player build says "disabled" and why. Space reads its details.
	///
	/// Enter starts placing the building. Placement is the one thing the player has no button for
	/// that works without a mouse (the game's own list starts a placement that follows the
	/// pointer), so the building goes to the map's placement starter instead of a click. The
	/// category button's own state still decides whether Enter may act: the tutorial locks the
	/// menu through it.
	/// </summary>
	internal static class BuildStop {
		public const string Key = "build";

		public static void Build(GraphBuilder b) {
			var panel = HudViews.Get<BuildingsPanel>();
			if (panel == null || !GraphBuilderControls.Shown(panel)) return;
			List<BuildingModel> buildings = GameMB.GameContentService.Buildings.Value;
			var construction = GameMB.ConstructionService;

			b.PushContext(Loc.T("settlement.build.name"));
			foreach (BuildingCategorySlot slot in panel.categories) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				BuildingCategoryModel category = slot.GetModel();
				if (category == null) continue;
				bool open = false, expanded = false;
				foreach (BuildingModel model in buildings) {
					// What the game's own list shows for the category (BuildingsSmallListTooltip.ShouldShow).
					if (model.category != category || !construction.ShouldShowInShop(model)) continue;
					if (!open) {
						var id = ControlId.Referenced(category, "settlement:build:category:" + category.Name);
						b.BeginGroup(id, GraphNodes.Group(() => category.displayName.Text, searchInside: true).WithShows(() => slot.button));
						open = true;
						// A closed category shows no buildings: they are not built at all, as the HUD
						// is built several times a second. A search builds them all (RenderAll).
						expanded = b.IsExpanded(id);
						if (!expanded) break;
					}
					b.AddItem(ControlId.Referenced(model, "settlement:build:" + model.Name), Node(model, slot));
				}
				if (open) b.EndGroup();
			}
			b.PopContext();
		}

		private static NodeVtable Node(BuildingModel model, BuildingCategorySlot slot) {
			var node = GraphNodes.Button(() => model.displayName.Text, () => Start(model, slot),
				() => model.CanConstruct() && Press.Usable(slot.button), pressWhenDisabled: true);
			node.WithValue(() => Cost(model), live: false);
			node.With(new NodeAnnouncement(() => Built(model), kind: AnnouncementKinds.Value));
			// "Size: 3x2", the encyclopedia's own sentence.
			node.With(new NodeAnnouncement(() => GameData.Text("GameUI_BuildingPreview_Size", model.size.x, model.size.y).TrimEnd('.')));
			// The glow the menu puts on a building unlocked since it was last looked at.
			node.With(new NodeAnnouncement(() => GameMB.GameContentService.NewBuildings.Contains(model) ? Loc.T("settlement.build.new") : null));
			// Why the game will not build it (its limit is reached), after "disabled".
			node.With(new NodeAnnouncement(() => model.CanConstruct() ? null : model.GetConstructionBlockDesc()));
			// What the build tooltip says it does.
			node.With(GraphNodes.TooltipPart(() => TextUtil.StripRichText(
				model.hasTooltipDesription ? model.tooltipDescription.Text : model.Description)));
			node.Look = () => model;
			node.Shows = () => SlotOf(model);
			var details = Details.Of(model);
			node.OnDetails = () => {
				GameMB.GameContentService.NewBuildings.Remove(model); // as the pointer over the slot does
				details();
			};
			return node;
		}

		// ---- the game's list follows the focus ----

		// The category whose list the focus last asked for, the panel it was set on, and the
		// category of the list the mod opened, which stays the mod's until it closes.
		private static BuildingCategoryModel _followed;
		private static BuildingsPanel _panel;
		private static BuildingCategoryModel _opened;

		/// <summary>True while the game's list is open because the mod opened it for the focus: the
		/// list's own screen (BuildingListScreen) then stays out, and the keyboard stays in the
		/// menu.</summary>
		internal static bool OpenedForFocus(BuildingsSmallListTooltip list)
			=> _opened != null && list != null && list.isShown && list.GetShownModel() == _opened;

		/// <summary>Every frame the settlement is the focused screen: while a building of the menu
		/// has the focus, the game's own list of its category is open, for a sighted onlooker, with
		/// that building's slot lit (<see cref="NodeVtable.Shows"/>); it closes when the focus
		/// leaves the buildings. Set each time the focus moves, so a list opened with the mouse
		/// stays until then.</summary>
		internal static void FollowFocus() {
			var panel = HudViews.Get<BuildingsPanel>();
			BuildingCategoryModel category = FocusedCategory(panel);
			if (category == _followed && panel == _panel) return;
			bool first = panel != _panel;
			_followed = category;
			_panel = panel;
			// A tutorial opens the menu's categories itself.
			if (panel == null || MB.TutorialService.IsActive()) return;
			var list = MB.TooltipsService.Get<BuildingsSmallListTooltip>();
			if (list == null) return;
			bool ours = OpenedForFocus(list);
			if (category != null) {
				// Not over a list the game opened itself (a tutorial, the mouse): that one is the
				// player's, with its own screen.
				if (list.isShown && !ours) return;
				if (!list.isShown || list.GetShownModel() != category) list.Show(category);
				_opened = category;
			} else {
				if (ours && !first) list.Hide();
				_opened = null;
			}
		}

		// The category of the building that has the focus; null anywhere else.
		private static BuildingCategoryModel FocusedCategory(BuildingsPanel panel) {
			if (panel == null || !GraphBuilderControls.Shown(panel)) return null;
			var navigator = Navigation.Active as GraphNavigator;
			if (navigator == null || !Equals(navigator.FocusedStop, Key)) return null;
			return (navigator.FocusedNodeId?.Reference as BuildingModel)?.category;
		}

		// The slot of the game's open list that shows the building, or null.
		private static Component SlotOf(BuildingModel model) {
			var list = MB.TooltipsService.Get<BuildingsSmallListTooltip>();
			if (list == null || !list.isShown) return null;
			foreach (BuildingSlot slot in list.slots)
				if (slot != null && slot.model == model && slot.gameObject.activeInHierarchy) return slot.button;
			return null;
		}

		// The slot is not clicked: placement starts on the mod's own cursor. A refusal plays the
		// failed sound the slot's own click would (BuildingSlot.OnLeftClick).
		private static void Start(BuildingModel model, BuildingCategorySlot slot) {
			if (!model.CanConstruct()) {
				MB.SoundsManager.PlayFailedSound();
				Tts.Speak(model.GetConstructionBlockDesc() ?? Loc.T("common.press.unavailable"), interrupt: true);
				return;
			}
			GameMB.GameContentService.NewBuildings.Remove(model); // as the pointer over the slot does
			// The starter says nothing when it refuses; what it starts announces itself.
			if (!Press.CanPress(slot.button) || !SettlementMap.BeginPlacement(model)) {
				MB.SoundsManager.PlayFailedSound();
				ControlNodes.Refuse();
				return;
			}
			MB.SoundsManager.PlayButtonSound(); // the slot's click (BuildingSlot.OnLeftClick)
		}

		// "5 Planks, 2 Bricks", at the cost the settlement's effects make it now.
		private static string Cost(BuildingModel model) {
			Good[] goods = GameMB.ConstructionService.GetConstructionCostFor(model);
			if (goods == null || goods.Length == 0) return null;
			var parts = new List<string>(goods.Length);
			var storage = GameMB.StorageService.GetStorage();
			foreach (Good good in goods)
				parts.Add(storage.GetAmount(good.name) >= good.amount ? Spoken.Good(good)
					: Loc.T("settlement.build.short", new { good = Spoken.Good(good) }));
			return Spoken.Join(parts);
		}

		// The number the menu's slot shows in its corner, when there are any.
		private static string Built(BuildingModel model) {
			int amount = model.showAggregateAmount
				? GameMB.ConstructionService.GetAggregatedAmount(model)
				: GameMB.BuildingsService.GetBuildingAmount(model);
			return amount > 0 ? Loc.T("settlement.build.built", new { amount }) : null;
		}
	}
}
