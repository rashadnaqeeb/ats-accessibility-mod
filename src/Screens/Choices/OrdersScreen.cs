using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite.View.HUD.Orders;

namespace ATSAccessibility.Screens.Choices {
	/// <summary>
	/// The orders list (the game's OrdersPopup). One line per order slot, whatever state the game
	/// shows it in:
	///
	/// - running: its name, each objective with its progress, and for a timed order the time
	///   left. Enter presses Deliver. Right of it is the slot's tracking switch.
	/// - waiting for a pick: Enter presses the slot's own button, which opens the pick
	///   (<see cref="OrderPickScreen"/>).
	/// - locked, completed, failed: a line saying so.
	///
	/// Space on any of them gives the order's page: objectives, rewards, time.
	/// </summary>
	public sealed class OrdersScreen: PopupScreen<OrdersPopup> {
		// The game's own words for the two states it shows without a text the slot holds.
		private const string Completed = "GameUI_Orders_CompletedLower";
		private const string Failed = "GameUI_Orders_Failed";

		public OrdersScreen() : base(titleKey: "choices.orders.title", close: p => p.hideButton) { }

		public override bool IsPlayerWindow => true;

		protected override void Build(GraphBuilder b, OrdersPopup popup) {
			b.BeginStop("orders");
			foreach (var slot in popup.slots)
				if (GraphBuilderControls.Shown(slot)) Order(b, slot);

			b.BeginStop("buttons");
			b.Button(popup.hideButton);
		}

		// Every state's node carries the slot's identity, so focus stays on the order when the
		// game moves it from one state to the next (picked, delivered, failed).
		private static void Order(GraphBuilder b, OrderSlot slot) {
			var id = ChoiceParts.Id(slot);
			var details = Details.Of(() => slot.state);

			if (GraphBuilderControls.Shown(slot.active)) {
				var active = slot.active;
				b.StartRow();
				b.AddItem(id, ControlNodes.Button(active.completeButton, () => active.nameText.text)
					.WithValue(() => ChoiceParts.Objectives(active.objectives))
					// The game writes a timed order's time left on its Deliver button. Not live: it ticks.
					.WithValue(() => active.model != null && active.model.canBeFailed ? active.buttonText.text : null, live: false)
					.WithValue(() => active.readyToCompleteContent.activeSelf ? Loc.T("choices.orders.ready") : null)
					.WithDetails(details)
					.WithResult(active.completeButton, () => Loc.T("choices.orders.delivered", new { name = Details.NameOf(slot.state) })));
				b.Toggle(active.trackToggle, () => Loc.T("choices.orders.track"));
				b.EndRow();
			} else if (GraphBuilderControls.Shown(slot.toPick)) {
				var toPick = slot.toPick;
				b.AddItem(id, ControlNodes.Button(toPick.pickButton, () => toPick.header.text).WithDetails(details));
			} else if (GraphBuilderControls.Shown(slot.locked)) {
				// "Locked", then the timer or what the slot says it waits for. Not live: the timer ticks.
				b.AddItem(id, GraphNodes.Text(() => Details.NameOf(slot.state))
					.WithValue(() => ChoiceParts.Texts(slot.locked), live: false)
					.WithDetails(details));
			} else if (GraphBuilderControls.Shown(slot.completed)) {
				b.AddItem(id, GraphNodes.Text(() => slot.completed.nameText.text)
					.WithValue(() => GameData.Text(Completed)).WithDetails(details));
			} else if (GraphBuilderControls.Shown(slot.failed)) {
				b.AddItem(id, GraphNodes.Text(() => slot.failed.nameText.text)
					.WithValue(() => GameData.Text(Failed)).WithDetails(details));
			}
		}
	}

	/// <summary>
	/// The order pick (the game's OrderPickPopup): the orders offered for one slot, then the
	/// Twitch poll and Close. An option reads as its name, its objectives with what is in storage
	/// for each, its rewards, and its time limit when it has one. Space gives the order's page.
	/// </summary>
	public sealed class OrderPickScreen: PopupScreen<OrderPickPopup> {
		private const string Failed = "GameUI_Orders_Failed";

		public OrderPickScreen() : base(titleKey: "choices.orderpick.title", close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, OrderPickPopup popup) {
			b.BeginStop("options");
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var details = Details.Of(() => slot.pick);
				// A timed offer that ran out shows no button.
				if (!GraphBuilderControls.Shown(slot.pickButton)) {
					b.LineOf(slot, () => Details.NameOf(slot.pick)).WithValue(() => GameData.Text(Failed)).WithDetails(details);
					continue;
				}
				b.Button(slot.pickButton, () => slot.nameText.text)
					.WithValue(() => Value(slot))
					.WithDetails(details)
					.WithPick(slot.pickButton, popup.IsShown, () => slot.pick, () => slot.nameText.text, () => slot.nameText.text);
			}

			b.BeginStop("buttons");
			b.Poll(popup.pollPanel);
			b.Button(popup.hideButton);
		}

		private static string Value(OrderPickSlot slot) {
			string rewards = ChoiceParts.Join(new[] {
				ChoiceParts.Effects(slot.rewards),
				GraphBuilderControls.Shown(slot.reputationReward) ? ChoiceParts.Effect(slot.reputationReward.model) : null,
			});
			return ChoiceParts.Join(new[] {
				ChoiceParts.Objectives(slot.objectives),
				rewards == null ? null : Loc.T("choices.orders.rewards", new { rewards }),
				GraphBuilderControls.Shown(slot.timeLeftText) ? Loc.T("choices.orders.time_limit", new { time = slot.timeLeftText.text }) : null,
			});
		}
	}
}
