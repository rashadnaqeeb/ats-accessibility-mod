using System;
using System.Collections.Generic;
using ATSAccessibility.Screens.Buildings;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings;
using Eremite.Buildings.UI.Ports;
using Eremite.Model;
using Eremite.View.HUD;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.BuildingsCivic {
	/// <summary>
	/// The strider port. After the shared sections (status, workers) come the panel's three boxes
	/// under the game's own headers, then its one button:
	///
	/// - Requirements: the expedition's level, then the goods for the strider and for the crew.
	/// - Progress: how long the expedition takes or has left, and what the port is waiting for.
	/// - Rewards: the blueprint category and the chances of each treasure chest; once the strider
	///   is back, the rewards themselves.
	/// - The button: start, cancel or claim, as the game labels it.
	///
	/// The shared construction, upgrades and effects sections stay: a port the game shows them
	/// for has them, and otherwise they declare nothing.
	/// </summary>
	internal static class PortLayout {
		private const int First = BuildingSections.Order.Recipes;

		public static void Register() {
			BuildingSections.For<PortPanel>((sections, panel) => {
				if (panel.port == null) return;
				bool returned = GraphBuilderControls.Shown(panel.rewardsPanel);
				sections.Add("port.requirements", First, "buildingscivic.port.requirements", b => Requirements(b, panel), panel.requirementsPanel);
				sections.Add("port.progress", First + 10, "buildingscivic.port.progress", b => Progress(b, panel), panel.timePanel);
				sections.Add("port.rewards", First + 20, "buildingscivic.port.rewards", b => {
					if (returned) Rewards(b, panel.rewardsPanel);
					else Chances(b, panel.rewardsPickPanel);
				}, returned ? (Component)panel.rewardsPanel : panel.rewardsPickPanel);
				sections.Add("port.action", First + 30, null, b => {
					b.Button(panel.button, () => panel.buttonText.text).OnActivate = () => PressButton(panel);
				});
			});
		}

		// The explanation the game gives for a box when the mouse rests on its background: the
		// first plain tooltip trigger in it. No field of the panel points at it.
		private static Action Hint(Component box)
			=> () => Details.OpenControl(box != null ? box.GetComponentInChildren<SimpleTooltipTrigger>() : null);

		// ---- requirements ----

		private static void Requirements(GraphBuilder b, PortPanel panel) {
			var box = panel.requirementsPanel;
			if (!GraphBuilderControls.Shown(box)) return;
			var port = panel.port;
			// A level changes the duration too, so a step says both. Once the strider has left, the
			// panel's clock counts down and is no longer the duration.
			Func<string> duration = () => port.WasExpeditionStarted() ? null : BuildingNodes.Fact(Loc.T("buildingscivic.port.duration"), panel.timePanel.timeText.text);
			var level = b.Stepper(() => Loc.T("buildingscivic.port.level"),
					() => Loc.T("common.amount.of", new { amount = port.state.expeditionLevel, max = port.GetCurrentExpeditionModel().maxLevel }),
					box.minusButton, box.plusButton)
				.WithValue(duration, live: false)
				.WithDetails(Hint(box))
				// The game fixes the level once the expedition is started.
				.WithRefusal(() => port.WasDecisionMade() ? Loc.T("buildingscivic.already_started") : null);
			var stepped = level.StateText;
			level.StateText = () => {
				string now = stepped?.Invoke();
				return string.IsNullOrEmpty(now) ? null : Spoken.Join(now, duration()); // empty after a refusal
			};

			Goods(b, box.strider, "GameUI_PortPanel_Requirements_StriderHeader");
			Goods(b, box.crew, "GameUI_PortPanel_Requirements_CrewHeader");
		}

		// The goods of one side, under the label the game shows over them. While the expedition is
		// being planned a line reads the good picked, the amount needed and the amount in storage,
		// and is a button where there are alternatives: Enter opens the game's ring of goods. Once
		// the decision is made it reads how much has been delivered.
		private static void Goods(GraphBuilder b, PortBaseGoodsPanel side, string gameKey) {
			if (!GraphBuilderControls.Shown(side)) return;
			string header = GameData.Text(gameKey);
			b.PushContext(GameData.IsMissing(header) ? null : header, null, positions: false);
			for (int i = 0; i < side.goodsSlots.Count; i++) {
				var slot = side.goodsSlots[i];
				if (!GraphBuilderControls.Shown(slot) || i >= side.Set.Length) continue;
				int set = i;
				// Asked of the panel, not the slot: the slot learns of a pick a frame later.
				Func<Good> good = () => side.GetCurrentGoodFor(set).ToGood();
				Func<string> choices = () => null;
				Func<string> lacking = () => side.HasEnoughGoods(good()) ? null : Loc.T("buildings.cost.lacking");
				NodeVtable node;
				if (side.port.WasDecisionMade()) {
					// Not live: the count goes up with every load the workers bring.
					node = GraphNodes.Text(() => Spoken.GoodName(good())).WithValue(() => slot.counter.text, live: false);
				} else {
					Func<string> label = () => Loc.T("common.pick.good", new {
						name = Spoken.GoodName(good()),
						need = good().amount,
						have = GameMB.StorageService.GetStorage().GetAmount(good().name),
					});
					node = slot.button.enabled ? ControlNodes.Button(slot.button, label) : GraphNodes.Text(label);
					if (slot.button.enabled) choices = () => Spoken.Alternatives(side.Set[set].goods.Length - 1);
				}
				node.SearchText = () => Spoken.GoodName(good());
				// One identity in every phase, so focus stays when the decision is made or undone.
				b.AddItem(BuildingNodes.Id(slot, "good"), node.WithValue(lacking).WithValue(choices, live: false).WithDetails(Details.Of(good)));
			}
			b.PopContext();
		}

		// ---- progress ----

		// The clock is read on arrival; what the port is waiting for is live.
		private static void Progress(GraphBuilder b, PortPanel panel) {
			if (!GraphBuilderControls.Shown(panel.timePanel)) return;
			b.Line(panel.timePanel, "time", () => Clock(panel))
				.WithValue(() => Phase(panel.port))
				.WithDetails(Hint(panel.timePanel));
		}

		private static string Clock(PortPanel panel) {
			var port = panel.port;
			string time = panel.timePanel.timeText.text;
			if (!port.WasExpeditionStarted()) return BuildingNodes.Fact(Loc.T("buildingscivic.port.duration"), time);
			string percent = Loc.T("common.value.percent", new { value = Mathf.FloorToInt(port.CalculateProgress() * 100f) });
			// Back home, the game's clock shows a dash.
			return port.AreRewardsWaiting() ? percent : Spoken.Join(BuildingNodes.Fact(Loc.T("buildingscivic.port.time_left"), time), percent);
		}

		// What the expedition is doing. Null while it is being planned.
		private static string Phase(Port port) {
			if (port.AreRewardsWaiting()) return Loc.T("buildingscivic.port.phase.returned");
			if (port.WasExpeditionStarted()) return Loc.T("buildingscivic.port.phase.traveling");
			if (!port.WasDecisionMade()) return null;
			// The port's workers carry the goods: without any, the game puts its "no workers" sign
			// over the building.
			return Loc.T(port.CountWorkers() == 0 ? "buildingscivic.port.phase.workers" : "buildingscivic.port.phase.collecting");
		}

		// ---- rewards ----

		// Before the strider is back: the blueprint category (Enter opens the game's ring of
		// categories until the decision is made) and the chance of each rarity of treasure chest.
		private static void Chances(GraphBuilder b, PortRewardsPickPanel box) {
			if (!GraphBuilderControls.Shown(box)) return;
			var category = box.categoryButton;
			if (GraphBuilderControls.Shown(category)) {
				Func<string> label = () => Loc.T("buildingscivic.port.category");
				var node = category.button.enabled ? ControlNodes.Button(category.button, label) : GraphNodes.Text(label);
				b.AddItem(BuildingNodes.Id(category, "category"), node
					.WithValue(() => category.current != null ? category.current.displayName.Text : Loc.T("buildingscivic.port.no_category"))
					.WithDetails(Hint(box)));
			} else {
				// Every other expedition brings only a chest; the game then leaves the category out.
				b.Line(box, "no blueprint", () => Loc.T("buildingscivic.port.no_blueprint")).WithDetails(Hint(box));
			}

			string chests = GameData.Text("GameUI_PortPanel_ExtraRewards_Tooltip_Header");
			b.PushContext(GameData.IsMissing(chests) ? null : chests, null, positions: false, hint: SectionHints.Of(box.slotsParent));
			foreach (var slot in box.slots) {
				// A chance of zero is a bar of no width.
				if (!GraphBuilderControls.Shown(slot) || slot.chance == null || slot.chance.chance <= 0) continue;
				var bar = slot;
				// The game tells the rarity by the bar's colour, and writes no number under 5%.
				b.Line(box, "chance:" + bar.chance.rarity, () => BuildingNodes.Fact(bar.chance.rarity.Localize(), Loc.T("common.value.percent", new { value = bar.chance.chance })))
					.WithDetails(Hint(box.slotsParent));
			}
			b.PopContext();
		}

		// The strider is back: what it brought.
		private static void Rewards(GraphBuilder b, PortRewardsPanel box) {
			var blueprint = box.blueprint;
			if (GraphBuilderControls.Shown(blueprint))
				b.Line(blueprint, "blueprint", () => BuildingNodes.Fact(Loc.T("buildingscivic.port.blueprint"), blueprint.model.displayName.Text))
					.WithThing(() => blueprint.model);
			CommonSections.Effect(b, box.perkReward);
			if (box.noneContent.activeInHierarchy)
				foreach (var text in box.noneContent.GetComponentsInChildren<TMP_Text>(false)) b.Text(text);
		}

		// ---- the button ----

		// Press the panel's button and say what came of it. What it does depends on the phase, so
		// the phase is looked at before the press, in the order the game's own handler does.
		private static void PressButton(PortPanel panel) {
			var port = panel.port;
			bool noCategory = panel.HasCategoryToPick();
			bool returned = port.AreRewardsWaiting();
			bool planned = !port.WasDecisionMade();
			string brought = returned ? Brought(panel.rewardsPanel) : null;
			if (!Press.Left(panel.button)) {
				// Greyed out while the strider is away: the reason is the button's own tooltip.
				if (port.WasExpeditionStarted() && !returned) Tts.Speak(panel.GetButtonTooltipText(), interrupt: true);
				else ControlNodes.Refuse();
				return;
			}
			// With no category picked the game refuses and blinks the category.
			string result = noCategory ? Loc.T("buildingscivic.port.pick_category")
				: returned ? (string.IsNullOrEmpty(brought) ? Loc.T("buildingscivic.port.claimed_nothing") : Loc.T("buildingscivic.port.claimed", new { rewards = brought }))
				: planned ? Phase(port)
				: Loc.T("buildingscivic.port.cancelled");
			Tts.Speak(result, interrupt: true);
		}

		private static string Brought(PortRewardsPanel box) {
			var names = new List<string>();
			if (GraphBuilderControls.Shown(box.blueprint)) names.Add(box.blueprint.model.displayName.Text);
			if (GraphBuilderControls.Shown(box.perkReward)) names.Add(box.perkReward.model.DisplayName);
			return string.Join(", ", names);
		}
	}
}
