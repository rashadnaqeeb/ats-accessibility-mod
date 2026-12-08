using System.Linq;
using ATSAccessibility.Screens.Economy;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite.View.HUD;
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
	///
	/// The first Tab stop is the row of buttons the game puts on top of this popup and of its
	/// siblings (trading post, trade routes, recipes, consumption, trends, payments): each opens
	/// that window in place of this one. Focus starts on the first running order, or with none running
	/// on the first order.
	/// </summary>
	public sealed class OrdersScreen: PopupScreen<OrdersPopup> {
		// The game's own words for the two states it shows without a text the slot holds.
		private const string Completed = "GameUI_Orders_CompletedLower";
		private const string Failed = "GameUI_Orders_Failed";

		public OrdersScreen() : base(titleKey: "choices.orders.title", close: p => p.hideButton) { }

		public override bool IsPlayerWindow => true;

		protected override void Build(GraphBuilder b, OrdersPopup popup) {
			b.Windows<SimpleOrdersPopupButton>(popup);

			b.BeginStop("orders");
			OrderSlot start = null;
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				if (start == null || (!GraphBuilderControls.Shown(start.active) && GraphBuilderControls.Shown(slot.active))) start = slot;
				Order(b, slot);
			}
			if (start != null) b.SetStart(ControlNodes.Id(start));

			b.BeginStop("buttons");
			b.Close(popup.hideButton);
		}

		// Every state's node carries the slot's identity, so focus stays on the order when the
		// game moves it from one state to the next (picked, delivered, failed).
		private static void Order(GraphBuilder b, OrderSlot slot) {
			var id = ControlNodes.Id(slot);
			var details = Details.Of(() => slot.state);

			if (GraphBuilderControls.Shown(slot.active)) {
				var active = slot.active;
				// No "disabled" while it cannot be delivered yet: the objectives say what is left, and
				// "ready to deliver" when it can.
				var deliver = ControlNodes.Button(active.completeButton, () => active.nameText.text);
				deliver.Announcements = deliver.Announcements.Where(part => part.Kind != AnnouncementKinds.Enabled).ToList();
				b.StartRow();
				b.AddItem(id, deliver
					// Not live: the line carries what is in storage, which changes all the time.
					.WithValue(() => ChoiceParts.Objectives(active.objectives), live: false)
					// The game writes a timed order's time left on its Deliver button. Not live: it ticks.
					.WithValue(() => active.model != null && active.model.canBeFailed ? active.buttonText.text : null, live: false)
					.WithValue(() => active.readyToCompleteContent.activeSelf ? Loc.T("choices.orders.ready") : null)
					.WithDetails(details)
					.WithResult(active.completeButton, () => Loc.T("choices.orders.delivered", new { name = Details.NameOf(slot.state) })));
				b.Toggle(active.trackToggle, () => Loc.T("choices.orders.track"));
				b.EndRow();
			} else if (GraphBuilderControls.Shown(slot.toPick)) {
				var toPick = slot.toPick;
				// The slot's own header is the pick popup's name word for word ("Choose an order"), which
				// would be heard twice on Enter, so an open slot reads "Pick order". A slot the game
				// holds back keeps the game's text, which says why ("Finish previous choice").
				// With a single offer the game takes it at once and opens no pick: then say what it took.
				b.AddItem(id, ControlNodes.Button(toPick.pickButton,
						() => toPick.pickButton.interactable ? Loc.T("choices.orders.to_pick") : toPick.header.text)
					.WithDetails(details)
					.WithResult(toPick.pickButton, () => GraphBuilderControls.Shown(slot.active)
						? Loc.T("common.pick.picked", new { name = slot.active.nameText.text })
						: null));
			} else if (GraphBuilderControls.Shown(slot.locked)) {
				// "Locked", then for a slot on a timer the slot's own "unlocks in" and time. Not live: it ticks.
				b.AddItem(id, GraphNodes.Text(() => Details.NameOf(slot.state))
					.WithValue(() => slot.locked.timerContent.activeSelf ? Spoken.Texts(slot.locked.timerContent.transform) : null, live: false)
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
	/// A timed offer that ran out stays in the list, saying so, and cannot be picked.
	/// </summary>
	public sealed class OrderPickScreen: PopupScreen<OrderPickPopup> {
		public OrderPickScreen() : base(titleKey: "choices.orderpick.title", close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, OrderPickPopup popup) {
			b.BeginStop("options");
			b.Dialogue(popup.dialogueRect);
			bool first = true;
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				if (first) b.SetStart(ControlNodes.Id(slot.pickButton));
				first = false;
				if (slot.failedContent.activeSelf) {
					// The game hides the button and the name of an offer that ran out. The line keeps
					// the button's identity, so focus stays on the offer when it runs out.
					b.AddItem(ControlNodes.Id(slot.pickButton), GraphNodes.Text(() => slot.nameText.text)
						.WithValue(() => Spoken.Texts(slot.failedContent.transform), live: false)
						.WithDetails(Details.Of(() => slot.pick)));
					continue;
				}
				b.Button(slot.pickButton, () => slot.nameText.text)
					.WithValue(() => Value(slot), live: false)
					.WithDetails(Details.Of(() => slot.pick))
					.WithPick(slot.pickButton, slot, popup.IsShown, null, () => slot.nameText.text, () => slot.nameText.text);
			}

			b.BeginStop("buttons");
			b.Poll(popup.pollPanel);
			b.Close(popup.hideButton);
		}

		private static string Value(OrderPickSlot slot) {
			string rewards = Spoken.Join(new[] {
				Spoken.Effects(slot.rewards),
				GraphBuilderControls.Shown(slot.reputationReward) ? Spoken.Effect(slot.reputationReward.model) : null,
			});
			return Spoken.Join(new[] {
				ChoiceParts.Objectives(slot.objectives),
				rewards == null ? null : Loc.T("choices.orders.rewards", new { rewards }),
				GraphBuilderControls.Shown(slot.timeLeftText) ? Loc.T("choices.orders.time_limit", new { time = slot.timeLeftText.text }) : null,
			});
		}
	}
}
