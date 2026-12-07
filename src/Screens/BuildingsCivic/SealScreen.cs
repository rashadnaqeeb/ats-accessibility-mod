using System;
using ATSAccessibility.Screens.Buildings;
using ATSAccessibility.Screens.Choices;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite.Buildings;
using Eremite.Buildings.UI.Seals;
using Eremite.View.HUD;
using Eremite.View.HUD.Orders;

namespace ATSAccessibility.Screens.BuildingsCivic {
	/// <summary>
	/// The Ancient Seal (the game's SealPanel). The seal is closed in stages (the game's kits);
	/// each stage offers a few parts and the player delivers one of them. The Tab stops:
	///
	/// - what the seal keeper says about the current stage;
	/// - the guardian: one line per stage, with the part delivered for it, or that it is the
	///   current one. Space reads what the game's tooltip says of it;
	/// - the current stage's parts, where focus starts. A part reads its name, what it needs and
	///   how much of that is there. Enter presses its deliver button, Space reads its description,
	///   Right opens its objectives and its tracking switch;
	/// - the reward for this stage, then the threat that is in force or comes with the next storm;
	/// - Close.
	///
	/// A delivered part turns the popup to the next stage, and focus goes to that stage's first
	/// part. Delivering the last one closes the popup and wins the game.
	/// </summary>
	public sealed class SealScreen: PopupScreen<SealPanel> {
		public SealScreen() : base(close: p => p.hideButton) { }

		public override object InitialFocusStop => "parts";

		protected override void Build(GraphBuilder b, SealPanel popup) {
			b.BeginStop("dialogue");
			b.Dialogue(popup.dialoguePanel);

			b.BeginStop("stages");
			b.PushContext(Heading(popup, "GuardianPanel/Header"), Loc.T("common.role.list"));
			foreach (var slot in popup.guardianPanel.slots) Stage(b, popup.seal, slot);
			b.PopContext();

			b.BeginStop("parts");
			Parts(b, popup);

			// The popup keeps no reference to these two panels; they are children of its content.
			b.BeginStop("effects");
			var reward = popup.content.GetComponentInChildren<SealKitRewardPanel>(true);
			if (reward != null) Effect(b, reward.slot, () => Heading(popup, "RewardPanel/Header"));
			var threat = popup.content.GetComponentInChildren<SealEffectsPanel>(true);
			if (threat != null)
				Effect(b, threat.slot, () => Trim(threat.headerText.text))
					// Not live: it ticks.
					.WithValue(() => GraphBuilderControls.Shown(threat.timerText)
						? Loc.T("buildingscivic.seal.threat_in", new { time = threat.timerText.text }) : null, live: false);

			b.BeginStop("buttons");
			b.Close(popup.hideButton);
		}

		// A heading of the popup that no field holds, by its place under the content object.
		private static string Heading(SealPanel popup, string path) {
			var text = PopupScreens.Header(popup, path);
			return text != null ? Trim(text.text) : null;
		}

		// A heading without the colon the game ends some with: the line adds its own.
		private static string Trim(string heading) => heading != null ? heading.TrimEnd(' ', '\u00a0', ':', '\uff1a') : null;

		private static int Number(Seal seal, SealKitState kit) => Array.IndexOf(seal.state.kits, kit) + 1;

		// ---- the guardian ----

		private static void Stage(GraphBuilder b, Seal seal, SealGuardianPartSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.state == null) return;
			b.Line(slot, "stage", () => {
				string stage = Loc.T("buildingscivic.seal.stage", new { number = Number(seal, slot.state) });
				return slot.IsCompleted() ? BuildingNodes.Fact(stage, seal.GetCompletedPartFor(slot.state).displayName.Text) : stage;
			})
				.WithValue(() => slot.IsCompleted() ? Loc.T("buildingscivic.seal.completed")
					: slot.IsCurrent() ? Loc.T("buildingscivic.seal.current") : null)
				.WithDetails(Details.OfControl(slot.trigger));
		}

		// ---- the parts of the current stage ----

		private static void Parts(GraphBuilder b, SealPanel popup) {
			var kit = popup.seal.GetFirstUncompletedKit();
			if (kit == null) return;
			b.PushContext(Loc.T("buildingscivic.seal.stage_of", new {
				number = Number(popup.seal, kit),
				count = popup.seal.state.kits.Length,
			}), Loc.T("common.role.list"));
			foreach (var slot in popup.slots)
				if (GraphBuilderControls.Shown(slot) && slot.order != null) Part(b, popup, kit, slot);
			b.PopContext();
		}

		// The game fills the same slots with the next stage's parts, so a part goes by its order.
		private static ControlId PartId(PartSlot slot) => BuildingNodes.Id(slot.order, "part");

		private static void Part(GraphBuilder b, SealPanel popup, SealKitState kit, PartSlot slot) {
			var seal = popup.seal;
			var part = slot.model;
			var button = slot.completeButton;
			var node = ControlNodes.Button(button, () => slot.nameText.text)
				// Not live: the line carries what is in storage, which changes all the time.
				.WithValue(() => ChoiceParts.Objectives(slot.objectivesSlots), live: false)
				// The button's own word: some parts are not "delivered".
				.WithValue(() => Press.CanPress(button) ? Loc.T("buildingscivic.seal.ready", new { action = slot.completeButtonText.text }) : null)
				.WithDetails(Details.OfControl(slot.iconTrigger))
				.WithResult(button, () => Delivered(seal, kit, part));
			var press = node.OnActivate;
			node.OnActivate = () => {
				press();
				if (seal.IsKitCompleted(kit) && !seal.IsSealCompleted()) Navigation.FocusNode(PartId(popup.slots[0]));
			};

			b.BeginGroup(PartId(slot), node);
			foreach (var objective in slot.objectivesSlots) Objective(b, objective);
			b.Toggle(slot.trackToggle, () => Loc.T("choices.orders.track"));
			b.EndGroup();
		}

		private static string Delivered(Seal seal, SealKitState kit, SealPartModel part) {
			if (!seal.IsKitCompleted(kit)) return null;
			string name = part.displayName.Text;
			return seal.IsSealCompleted()
				? Loc.T("buildingscivic.seal.finished", new { name })
				: Loc.T("buildingscivic.seal.delivered", new { name, reward = Spoken.Effect(seal.GetModelFor(kit).reward) });
		}

		private static void Objective(GraphBuilder b, ObjectiveSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.logic == null) return;
			b.Line(slot.state, "objective", () => OrderObjectiveRenderer.Summary(new OrderObjective(slot.logic, slot.state)))
				.WithValue(() => GraphBuilderControls.Shown(slot.warningMarker) ? slot.logic.GetWarningText() : null)
				.WithDetails(Details.Of<object>(() => new OrderObjective(slot.logic, slot.state)));
		}

		// ---- the reward and the threat ----

		// "Next Reward: Box of Tools, 6". An effect that gives a building has a preview button;
		// Enter presses it.
		private static NodeVtable Effect(GraphBuilder b, EffectSlot slot, Func<string> heading) {
			Func<string> label = () => {
				string head = heading();
				return string.IsNullOrWhiteSpace(head) ? slot.model.DisplayName : BuildingNodes.Fact(head, slot.model.DisplayName);
			};
			bool shown = GraphBuilderControls.Shown(slot) && slot.model != null;
			var node = shown && GraphBuilderControls.Shown(slot.interactionButton)
				? ControlNodes.Button(slot.interactionButton, label)
				: GraphNodes.Text(label);
			node.WithValue(() => slot.model.GetAmountText()).WithDetails(Details.Of(() => slot.model));
			if (shown) b.AddItem(BuildingNodes.Id(slot, "effect"), node);
			return node;
		}
	}
}
