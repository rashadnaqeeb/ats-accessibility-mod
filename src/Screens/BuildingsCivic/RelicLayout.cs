using System;
using System.Collections.Generic;
using ATSAccessibility.Screens.Buildings;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings;
using Eremite.Buildings.UI;
using Eremite.Buildings.UI.Relics;
using Eremite.Model;
using Eremite.View.HUD;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ATSAccessibility.Screens.BuildingsCivic {
	/// <summary>
	/// A glade event or a ruin (the game's RelicPanel). Between the shared status and workers
	/// sections come the panel's own boxes, then its buttons:
	///
	/// - Effects while the event stands unsolved: those in force, and for an event that gets
	///   worse, what comes next and in how long.
	/// - Decision, for an event with several ways to solve it: each option is one line that Enter
	///   picks and Right opens into what it needs (goods, with the game's ring of alternatives
	///   on Enter), what happens while it is worked on, and what it rewards. Then the working
	///   time of the picked option and, once started, the progress.
	/// - Requirements, for an event with one way: the same lines without the options.
	/// - Rewards, where they are not under an option: the reward sets to pick from, or rewards
	///   that change with time.
	/// - Workers (shared).
	/// - One line that is the start button (its text is the game's own and names what is
	///   missing; pressing it while something is missing says the game's explanation), then
	///   Cancel, which must be held, then "Completed".
	/// - After solving: the reward goods waiting to be carried to the warehouse.
	///
	/// A goods reward and a waiting good can be moved up and down their list with Left and Right,
	/// which is the game's Shift and click and Ctrl and click on them.
	/// </summary>
	internal static class RelicLayout {
		private const int First = BuildingSections.Order.Construction + 10;
		private const int Last = BuildingSections.Order.Workers + 10;

		private const string RequirementsHeader = "GameUI_RelicPanel_RequirementsHeader";
		private const string RewardsHeader = "GameUI_RelicPanel_RewardsHeader";

		public static void Register() {
			BuildingSections.For<RelicPanel>((sections, panel) => {
				if (panel.current == null) return;
				sections.Add("relic.threats", First, "buildingscivic.relic.section.threats", b => Threats(b, panel.effects), panel.effects);
				sections.Add("relic.decision", First + 10, "buildingscivic.relic.section.decision", b => Decision(b, panel), hintPart: panel.decision);
				sections.Add("relic.requirements", First + 20, "buildingscivic.relic.section.requirements", b => Requirements(b, panel), panel.progress);
				sections.Add("relic.rewards", First + 30, "buildingscivic.relic.section.rewards", b => Rewards(b, panel), panel.rewards);
				sections.Add("relic.start", Last, null, b => Buttons(b, panel));
				sections.Add("relic.waiting", Last + 10, "buildingscivic.relic.section.waiting", b => Waiting(b, panel.storagePanel), panel.storagePanel);
			});
		}

		// ---- effects while unsolved ----

		private static void Threats(GraphBuilder b, RelicEffectsPanel effects) {
			if (!GraphBuilderControls.Shown(effects)) return;
			if (effects.regularParent.activeInHierarchy)
				foreach (var slot in effects.regularSlots) Effect(b, slot, "threat");
			Changing(b, effects.dynamicPanel, effects.dynamicPanel.fromSlots, effects.dynamicPanel.toSlots, effects.dynamicPanel.timerText);
			if (effects.permanentMarker.activeInHierarchy)
				b.Line(effects, "permanent", () => GameData.Text("Effect_PermanentEffectAddon"));
		}

		// Effects or rewards that change with time: what holds now, then what comes when the
		// game's timer runs out.
		private static void Changing(GraphBuilder b, Component panel, List<EffectSlot> now, List<EffectSlot> next, TMP_Text timer) {
			if (!GraphBuilderControls.Shown(panel)) return;
			foreach (var slot in now) Effect(b, slot, "now");
			foreach (var slot in next)
				Effect(b, slot, "next", name => Loc.T("buildingscivic.relic.next", new { time = timer.text, effect = name }));
		}

		// One effect slot as a line: the effect's name and amount, in a phrase when given. The
		// clock in a phrase is read on arrival only. Where the game gives the slot a button (an
		// effect that can be looked at on the map), Enter presses it.
		private static void Effect(GraphBuilder b, EffectSlot slot, string part, Func<string, string> phrase = null, Func<string> value = null) {
			if (!GraphBuilderControls.Shown(slot) || slot.model == null) return;
			Func<string> name = () => Spoken.Effect(slot.model);
			Func<string> text = phrase != null ? () => phrase(name()) : name;
			var node = GraphBuilderControls.Shown(slot.interactionButton) ? ControlNodes.Button(slot.interactionButton, text) : GraphNodes.Text(text);
			node.SearchText = name;
			if (value != null) node.WithValue(value);
			b.AddItem(BuildingNodes.Id(slot, part), node.WithThing(() => slot.model));
		}

		// ---- the decision ----

		private static void Decision(GraphBuilder b, RelicPanel panel) {
			var decision = panel.decision;
			if (!GraphBuilderControls.Shown(decision)) return;
			var relic = panel.current;
			foreach (var slot in decision.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var option = slot;
				var head = Option(relic, option.button, option.label, option.tooltipTrigger, option.decisionIndex)
					// The game locks the decision once the event is started.
					.WithRefusal(() => relic.IsInvestigationStarted() ? Loc.T("buildingscivic.already_started") : null);
				b.BeginGroup(BuildingNodes.Id(option, "option"), head);
				if (AnyShown(option.goodsSlots) || AnyShown(option.workingEffects)) {
					b.PushContext(GameData.Text(RequirementsHeader), null, positions: false);
					foreach (var good in option.goodsSlots) Good(b, good, option.HasEnoughGoods);
					foreach (var effect in option.workingEffects) WorkingEffect(b, effect);
					b.PopContext();
				}
				var set = SetFor(panel.rewards, option.decisionIndex);
				if (set != null && AnyShown(set.slots)) {
					b.PushContext(GameData.Text(RewardsHeader), null, positions: false);
					RewardLines(b, set);
					b.PopContext();
				}
				b.EndGroup();
			}
			Work(b, relic, decision.mainWorkingTimeText, decision.progressText);
		}

		// One way to solve the event, or one reward set: a choice the game marks with a tick.
		// Space reads the game's note on the option's tag where it has one, else the event's page.
		private static NodeVtable Option(Relic relic, Button button, TMP_Text label, SimpleTooltipRemoteTrigger tag, int index, string lone = null) {
			var node = ControlNodes.Choice(button, () => relic.state.decisionIndex == index, () => {
				if (!string.IsNullOrWhiteSpace(TextUtil.StripRichText(label.text))) return label.text;
				return lone ?? Loc.T("common.pick.option", new { number = index + 1 });
			});
			// While none is chosen, each says so: the event cannot start before one is.
			node.WithValue(() => relic.state.decisionIndex < 0 ? Loc.T("buildingscivic.relic.not_selected") : null, live: false);
			node.OnDetails = () => {
				if (tag != null && tag.enabled) Details.OpenControl(tag);
				else Details.Open(relic);
			};
			node.With(GraphNodes.TooltipPart(() => tag != null && tag.enabled ? TooltipReader.DescriptionOf(tag, label.text) : null));
			return node;
		}

		// The reward set the game shows for a decision, when the rewards box is showing sets.
		private static RelicRewardsSetSlot SetFor(RelicRewardsPanel rewards, int decisionIndex) {
			if (!GraphBuilderControls.Shown(rewards) || !rewards.setsParent.activeInHierarchy) return null;
			foreach (var set in rewards.sets)
				if (GraphBuilderControls.Shown(set) && set.decisionIndex == decisionIndex) return set;
			return null;
		}

		private static bool HasOption(RelicDecisionPanel decision, int decisionIndex) {
			if (!GraphBuilderControls.Shown(decision)) return false;
			foreach (var slot in decision.slots)
				if (GraphBuilderControls.Shown(slot) && slot.decisionIndex == decisionIndex) return true;
			return false;
		}

		private static bool AnyShown<T>(List<T> slots) where T : Component {
			foreach (var slot in slots)
				if (GraphBuilderControls.Shown(slot)) return true;
			return false;
		}

		// ---- requirements ----

		private static void Requirements(GraphBuilder b, RelicPanel panel) {
			var progress = panel.progress;
			if (!GraphBuilderControls.Shown(progress)) return;
			foreach (var good in progress.goodsSlots) Good(b, good, progress.HasEnoughGoods);
			foreach (var objective in progress.objectives) CommonSections.Objective(b, objective);
			foreach (var effect in progress.workingEffects) WorkingEffect(b, effect);
			Work(b, panel.current, progress.mainWorkingTimeText, progress.progressText);
		}

		// One required good. Before the start: the good picked, the amount needed and what is in
		// storage; where another good will do, it is a button and Enter opens the game's ring of
		// goods. After the start: how much has been delivered of how much. A good the game marks
		// as short (it counts what is already on its way) says so.
		private static void Good(GraphBuilder b, GoodsSetSlot slot, Func<Good, bool> enough) {
			if (!GraphBuilderControls.Shown(slot) || slot.current.IsNone()) return;
			// The slot keeps its set only while the good can still be changed.
			Func<int> stored = () => GameMB.StorageService.GetAmount(slot.current.name);
			Func<string> label = () => slot.set != null
				? Loc.T("common.pick.good", new { name = Spoken.GoodName(slot.current), need = slot.current.amount, have = stored() })
				: BuildingNodes.Fact(Spoken.GoodName(slot.current), slot.counter.text);
			Func<string> inStorage = () => slot.set != null ? null : Loc.T("buildingscivic.goods.stored", new { amount = stored() });
			Func<string> choices = () => slot.set != null ? Spoken.Alternatives(slot.set.goods.Length - 1) : null;
			// One identity either way: the game switches the slot's button off at the start.
			var node = slot.button.enabled ? ControlNodes.Button(slot.button, label) : GraphNodes.Text(label);
			node.SearchText = () => Spoken.GoodName(slot.current);
			b.AddItem(BuildingNodes.Id(slot, "good"), node
				.WithValue(inStorage, live: false)
				// After the start the slot holds what was delivered, not what is needed: its mark tells.
				.WithValue(() => (slot.set != null ? !enough(slot.current) : RecipeSections.Lacking(slot.highlight)) ? Loc.T("buildings.cost.lacking") : null)
				.WithValue(choices, live: false)
				.WithThing(() => slot.current));
		}

		private static void WorkingEffect(GraphBuilder b, RelicWorkingEffectSlot slot) {
			if (!GraphBuilderControls.Shown(slot)) return;
			// The game frames the effect differently while it is in force.
			Effect(b, slot.effectSlot, "working", name => Loc.T("buildingscivic.relic.while_working", new { effect = name }),
				() => slot.activeFrame.gameObject.activeSelf ? Loc.T("buildingscivic.relic.active") : null);
		}

		// The working time the game shows (it counts the workers assigned) and, once started,
		// the progress. Both tick, so they are read on arrival only.
		private static void Work(GraphBuilder b, Relic relic, TMP_Text time, TMP_Text progress) {
			if (relic.HasWorkingTime()) b.Text(time);
			if (relic.IsInvestigationStarted())
				b.Line(progress, () => BuildingNodes.Fact(Loc.T("buildings.construction.progress"), progress.text));
		}

		// ---- rewards ----

		private static void Rewards(GraphBuilder b, RelicPanel panel) {
			var rewards = panel.rewards;
			if (!GraphBuilderControls.Shown(rewards)) return;
			var relic = panel.current;
			if (rewards.setsParent.activeInHierarchy) {
				// The sets that are not already read under a decision's option.
				var sets = new List<RelicRewardsSetSlot>();
				foreach (var set in rewards.sets)
					if (GraphBuilderControls.Shown(set) && !HasOption(panel.decision, set.decisionIndex)) sets.Add(set);
				foreach (var set in sets) {
					if (sets.Count > 1) {
						b.BeginGroup(BuildingNodes.Id(set, "option"), Option(relic, set.button, set.label, set.tooltipTrigger, set.decisionIndex));
						RewardLines(b, set);
						b.EndGroup();
					} else {
						// A lone set still has to be ticked before the game lets the event start.
						b.AddItem(BuildingNodes.Id(set, "option"),
							Option(relic, set.button, set.label, set.tooltipTrigger, set.decisionIndex, Loc.T("buildingscivic.relic.accept")));
						RewardLines(b, set);
					}
				}
			}
			Changing(b, rewards.dynamicPanel, rewards.dynamicPanel.fromSlots, rewards.dynamicPanel.toSlots, rewards.dynamicPanel.timerText);
			if (rewards.regularParent.activeInHierarchy)
				foreach (var slot in rewards.regularSlots) Reward(b, slot, rewards.regularSlots, "reward");
		}

		private static void RewardLines(GraphBuilder b, RelicRewardsSetSlot set) {
			foreach (var slot in set.slots) Reward(b, slot, set.slots, "reward:" + set.decisionIndex);
		}

		// One reward. The game lets goods rewards be put in order (Shift and click moves one
		// earlier, Ctrl and click later): here Left and Right. The line goes by its effect, so
		// focus moves with it.
		private static void Reward(GraphBuilder b, RelicRewardSlot slot, List<RelicRewardSlot> all, string part) {
			if (!GraphBuilderControls.Shown(slot) || slot.model == null) return;
			var model = slot.model;
			Func<string> name = () => Spoken.Effect(model);
			var node = GraphNodes.Text(name);
			node.SearchText = name;
			node.WithThing(() => model);
			if (slot.button.enabled)
				Reorder(node, slot.button, () => {
					int index = 0, count = 0;
					foreach (var other in all) {
						if (!GraphBuilderControls.Shown(other)) continue;
						count++;
						if (other.model == model) index = count;
					}
					return Loc.T("common.nav.position", new { index, count });
				});
			b.AddItem(BuildingNodes.Id(model, part), node);
		}

		// Left and Right as the game's two modified clicks on a slot that can be moved in its
		// list, which is the order the goods are brought in; the place it has afterwards is spoken
		// under the game's name for it: "Delivery Priority: 2 of 3".
		private static void Reorder(NodeVtable node, Button button, Func<string> place) {
			node.OnAdjust = (sign, large) => {
				string before = place();
				if (!Press.Left(button, sign < 0 ? ClickModifier.More : ClickModifier.Control) || place() == before) {
					ControlNodes.Refuse();
					return;
				}
				Tts.Speak(BuildingNodes.Fact(GameData.Text("GameUI_RelicPanel_Rewards_PrioTooltip_Header"), place()), interrupt: true);
			};
		}

		// ---- start and cancel ----

		// One line for the whole life of the event, with one identity, so that focus stays on it
		// and each change of its name is spoken:
		// - Start, under the game's own text, which names what is missing. A press the game
		//   refuses says the explanation from the button's tooltip.
		// - Cancel, once started, which must be held.
		// - "Completed" once the event is solved: most of the panel goes then, and this is how
		//   a player waiting on the line hears it.
		// The game hides Start at the press and shows Cancel, or resolves the event, a moment
		// later; the line reads from the event's state, so it has no gap.
		private static void Buttons(GraphBuilder b, RelicPanel panel) {
			var relic = panel.current;
			var start = panel.startButton;
			var cancel = panel.cancelButton;
			Func<bool> solved = () => relic.IsInvestigationFinished() || (relic.IsInvestigationStarted() && Instant(relic));
			Func<bool> starts = () => GraphBuilderControls.Shown(start);
			Func<bool> cancels = () => GraphBuilderControls.Shown(cancel) || relic.CanCancel();
			if (!solved() && !starts() && !cancels() && !relic.IsInvestigationStarted()) return;

			// The cancel button's own text. In the moment before the game shows the button it is
			// asked for by the text's key: a text that was never shown still holds the prefab's.
			Func<string> cancelName = () => {
				if (!GraphBuilderControls.Shown(cancel)) {
					var key = cancel.GetComponentInChildren<Eremite.View.LocalizationText>(true);
					if (key != null) return GameData.Text(key.Key);
				}
				var text = cancel.GetComponentInChildren<TMP_Text>(true);
				return text != null ? text.text : null;
			};
			Func<string> name = () => solved() ? Loc.T("buildingscivic.relic.finished")
				: starts() ? StartName(panel)
				: cancels() ? cancelName()
				: Loc.T("buildingscivic.relic.started");
			string result = null;
			var node = GraphNodes.Button(name, () => {
				result = null;
				if (solved()) return;
				if (starts()) {
					if (!Press.Left(start)) { ControlNodes.Refuse(); return; }
					result = !relic.IsInvestigationStarted() ? panel.GetButtonTooltipDesc()
						: Instant(relic) ? Loc.T("buildingscivic.relic.finished")
						: Spoken.Join(Loc.T("buildingscivic.relic.started"), relic.CanCancel() ? cancelName() : null);
				} else if (cancels()) {
					if (!Press.Hold(cancel)) ControlNodes.Refuse();
					else result = Loc.T("common.press.hold");
				}
			}, () => solved() || (Press.Usable(starts() ? (Component)start : cancel)));
			node.StateText = () => result;
			node.With(GraphNodes.TooltipPart(() => starts() ? panel.GetButtonTooltipDesc() : cancels() ? GameData.Text("GameUI_RelicPanel_CancelButtonTooltip_Desc") : null));
			node.OnDetails = () => {
				if (starts()) Details.OpenControl(panel.buttonTooltipTrigger);
				else if (cancels()) Details.OfText(() => GameData.Text("GameUI_RelicPanel_CancelButtonTooltip_Header"),
					() => GameData.Text("GameUI_RelicPanel_CancelButtonTooltip_Desc"))();
				else Details.Open(relic);
			};
			b.AddItem(BuildingNodes.Id(panel, "action"), node.WithLiveName());
		}

		// The start button's own text. While goods are missing for an event that asks for them up
		// front it is the bare "No materials", so the line says what cannot be started.
		private static string StartName(RelicPanel panel) {
			// Told by the text itself: the game writes it a moment after the goods change.
			if (panel.startButtonText.text != GameData.Text("GameUI_NoGoodsIconTooltip_Relic_Header")) return panel.startButtonText.text;
			var model = panel.current.model;
			return BuildingNodes.Fact(model.overridePanelButton ? model.panelButtonText.Text : GameData.Text("GameUI_RelicPanel_ButtonText_Default"),
				panel.startButtonText.text);
		}

		// Whether a started event has nothing left to wait for: the game resolves it on its next
		// update, a moment after the press.
		private static bool Instant(Relic relic)
			=> relic.IsInvestigationFinished()
				|| (relic.AllRelicGoodsDelivered() && !relic.HasWorkingTime() && (!relic.HasOrder() || relic.IsOrderCompleted()));

		// ---- after solving ----

		// The reward goods still lying at the event. Keyed by the good: the game deals the slots
		// out again as goods are carried away or moved in the list.
		private static void Waiting(GraphBuilder b, RelicStoragePanel storage) {
			if (!GraphBuilderControls.Shown(storage)) return;
			foreach (var slot in storage.slots) {
				if (!GraphBuilderControls.Shown(slot) || slot.good.IsNone()) continue;
				var held = slot;
				string good = held.good.name;
				Func<string> name = () => Spoken.Good(held.good);
				var node = GraphNodes.Text(name);
				node.SearchText = () => Spoken.GoodName(held.good);
				node.OnDetails = Details.Of(() => held.good);
				Reorder(node, held.button, () => {
					int index = 0, count = 0;
					foreach (var other in storage.slots) {
						if (!GraphBuilderControls.Shown(other)) continue;
						count++;
						if (other.good.name == good) index = count;
					}
					return Loc.T("common.nav.position", new { index, count });
				});
				b.AddItem(BuildingNodes.Id(storage, "good:" + good), node);
			}
		}
	}
}
