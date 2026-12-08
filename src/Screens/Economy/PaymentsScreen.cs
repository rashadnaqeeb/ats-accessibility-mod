using System;
using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Model;
using Eremite.Model.State;
using Eremite.View.Popups.Recipes;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// The payments window: what the settlement owes. The stops: the game's row of windows (when
	/// this popup has it), what the collector says, the payments, Close. Focus starts in the
	/// payments, on a line that says how many are due, or the game's own "no payments" text.
	///
	/// A payment is a tree group: what is owed, what it is and to whom, when it is due. Inside are
	/// the slot's Pay button, its automatic payment dropdown and the penalty.
	///
	/// Payments come and go while the window is open (paid, paid automatically, overdue) and the
	/// game hands its slots out again by position, so every line belongs to the payment's state
	/// object. When a payment goes, focus moves to a neighbour; when the last goes, to the line
	/// at the top, which then reads the "no payments" text.
	/// </summary>
	public sealed class PaymentsScreen: PopupScreen<PaymentsPopup> {
		private const string PaymentsStop = "payments";

		public PaymentsScreen() : base(titleKey: "economy.payments.title", close: p => p.hideButton) { }

		public override bool IsPlayerWindow => true;

		public override object InitialFocusStop => PaymentsStop;

		protected override void Build(GraphBuilder b, PaymentsPopup popup) {
			b.Windows<PaymentsPopupButton>(popup);

			b.BeginStop("dialogue");
			b.Dialogue(popup, "Dialogue With Title");

			b.BeginStop(PaymentsStop);
			// Always there, under one id: where focus lands when the last payment goes.
			b.Line("economy:payments:due", () => GraphBuilderControls.Shown(popup.noPaymentsText)
				? popup.noPaymentsText.text
				: Loc.T("economy.payments.count", new { count = Count(popup) }));
			foreach (var slot in popup.slots)
				if (GraphBuilderControls.Shown(slot)) Payment(b, popup, slot);

			b.BeginStop("buttons");
			b.Close(popup.hideButton);
		}

		private static int Count(PaymentsPopup popup) {
			int count = 0;
			foreach (var slot in popup.slots)
				if (slot.gameObject.activeSelf) count++;
			return count;
		}

		private static PaymentSlot Find(PaymentsPopup popup, PaymentState state) {
			foreach (var slot in popup.slots)
				if (GraphBuilderControls.Shown(slot) && ReferenceEquals(slot.state, state)) return slot;
			return null;
		}

		// ---- a payment ----

		// Two payments can be alike in everything (the same loan taken twice), so the key holds the
		// state object itself, which compares by reference.
		private static ControlId Id(PaymentState state, string part) => ControlId.Referenced(state, (state, part));

		private static void Payment(GraphBuilder b, PaymentsPopup popup, PaymentSlot slot) {
			var state = slot.state;
			Func<string> owed = () => Details.NameOf(state.payment);

			var head = GraphNodes.Group(owed)
				.WithValue(() => slot.typeText.text, live: false)
				.WithValue(() => slot.sourceText.text, live: false)
				// Not live: the time ticks.
				.WithValue(() => Loc.T("economy.payments.due", new {
					season = state.dueDate.season.Localize(), state.dueDate.year, time = slot.timeText.text }), live: false)
				.WithDetails(Details.Of(() => slot.model));
			b.BeginGroup(Id(state, "payment"), Land(head));
			b.AddItem(Id(state, "pay"), Land(Pay(popup, state, owed)));
			b.AddItem(Id(state, "auto"), Land(Auto(popup, state)));
			var penalty = GraphNodes.Text(() => Loc.T("economy.payments.penalty", new { effect = OrderRenderer.RewardLine(slot.penalty.model) }))
				.With(GraphNodes.TooltipPart(() => slot.penalty.model.Description))
				.WithDetails(Details.Of(() => slot.penalty.model));
			b.AddItem(Id(state, "penalty"), Land(penalty));
			b.EndGroup();
		}

		// When the focused line goes with its payment, focus moves to the nearest line of another.
		private static NodeVtable Land(NodeVtable node) {
			node.LandGroup = PaymentsStop;
			return node;
		}

		// The game greys the button while the goods are not in storage. A payment that went through
		// leaves the list, so the key's result is said here.
		private static NodeVtable Pay(PaymentsPopup popup, PaymentState state, Func<string> owed) {
			return GraphNodes.Button(
				() => {
					var slot = Find(popup, state);
					return (slot != null ? ControlLabels.Of(slot.button) : null) ?? Loc.T("economy.payments.pay");
				},
				() => {
					var slot = Find(popup, state);
					if (slot != null && !slot.button.interactable)
						Tts.Speak(Loc.T("economy.payments.cant_pay", new {
							name = MB.Settings.GetGood(state.payment.name).displayName.Text,
							amount = GameMB.StorageService.Main.GetAmount(state.payment.name) }), interrupt: true);
					else if (slot == null || !Press.Left(slot.button)) ControlNodes.Refuse();
					else Tts.Speak(Loc.T("economy.payments.paid", new { goods = owed() }), interrupt: true);
				},
				() => {
					var slot = Find(popup, state);
					return slot == null || Press.Usable(slot.button);
				}, pressWhenDisabled: true).WithDetails(Details.Of(() => state.payment));
		}

		// An option's text. Some languages write "none" as a bare dash, which says nothing.
		private static string Option(string text) => string.IsNullOrEmpty(text) || text.Any(char.IsLetterOrDigit) ? text : Loc.T("economy.payments.auto_none");

		// The slot's dropdown. Its list stays open over the popup while payments come and go, so the
		// slot that shows this payment is looked up again when the player picks.
		private static NodeVtable Auto(PaymentsPopup popup, PaymentState state) {
			// The game heads the column itself ("Auto Payment"); its tooltip explains the options.
			Func<string> name = () => {
				var label = popup.content.Find("Scroll/Labels/Auto");
				var text = label != null ? label.GetComponent<TMPro.TMP_Text>() : null;
				return text != null && !string.IsNullOrWhiteSpace(text.text) ? text.text : Loc.T("economy.payments.auto");
			};
			var node = GraphNodes.Dropdown(name,
				() => {
					var slot = Find(popup, state);
					return slot != null ? Option(ControlNodes.DropdownValue(slot.autoDropdown.dropdown)) : null;
				},
				() => {
					var slot = Find(popup, state);
					if (slot == null) return;
					var options = new List<string>();
					foreach (var option in slot.autoDropdown.dropdown.options) options.Add(Option(option.text));
					ChoiceSubmenuScreen.Open(name(), options, slot.autoDropdown.dropdown.value, index => {
						var live = Find(popup, state);
						if (live == null || !Set.Dropdown(live.autoDropdown.dropdown, index)) ControlNodes.Refuse();
					});
				},
				() => {
					var slot = Find(popup, state);
					return slot == null || Press.Usable(slot.autoDropdown.dropdown);
				});
			node.OnDetails = () => {
				var slot = Find(popup, state);
				if (slot != null) Details.OpenControl(slot.autoDropdown.dropdown);
			};
			return node;
		}
	}
}
