using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Model;
using Eremite.Services.Twitch;
using Eremite.View.HUD;
using Eremite.View.HUD.Orders;
using Eremite.View.Popups;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.Choices {
	/// <summary>
	/// What the pick screens share that is theirs alone: the words for an order's objectives and
	/// the Twitch poll panel. Everything else they are made of (goods, effects, lines over slots,
	/// a press that says what it did) is in <c>src/UI/Controls</c>.
	/// </summary>
	internal static class ChoiceParts {
		/// <summary>An order's objectives as its shown objective slots hold them, each with its
		/// progress when the order is running and what is in storage.</summary>
		public static string Objectives(IEnumerable<ObjectiveSlot> slots) {
			var parts = new List<string>();
			foreach (var slot in slots)
				if (GraphBuilderControls.Shown(slot) && slot.logic != null) parts.Add(Objective(slot));
			return Spoken.Join(parts);
		}

		// One objective. The marker is on one the settlement cannot meet yet (a building it lacks).
		private static string Objective(ObjectiveSlot slot)
			=> Spoken.Join(OrderObjectiveRenderer.Summary(new OrderObjective(slot.logic, slot.state)),
				GraphBuilderControls.Shown(slot.warningMarker) ? OrderObjectiveRenderer.Warning(slot.logic) : null);

		/// <summary>Why an order (or a seal's part) cannot be delivered yet: the objectives it has not
		/// met, as the game tests them (OrdersService.CanComplete). Null when all are met.</summary>
		public static string NotComplete(IEnumerable<ObjectiveSlot> slots) {
			var parts = new List<string>();
			foreach (var slot in slots)
				if (GraphBuilderControls.Shown(slot) && slot.logic != null && slot.state != null && !slot.logic.IsCompleted(slot.state))
					parts.Add(Objective(slot));
			return parts.Count == 0 ? null : Loc.T("choices.orders.not_complete", new { objectives = Spoken.Join(parts) });
		}

		/// <summary>Why a Twitch poll holds an option of a pick back: the vote is not over, or the
		/// option lost it. Null when the poll lets it be picked, or there is no poll.</summary>
		public static string PollRefusal(IPickState pick, int index) {
			var polls = MB.TwitchPollService;
			if (pick == null || polls.CanPick(pick, index)) return null;
			return Loc.T(polls.GetPhaseFor(pick) == TwitchPollPhase.Done ? "choices.poll.lost" : "choices.poll.running");
		}

		/// <summary>An order's rewards, each with what it does.</summary>
		public static string Rewards(IEnumerable<EffectSlot> slots, EffectSlot reputation) {
			var parts = new List<string>();
			foreach (var slot in slots)
				if (GraphBuilderControls.Shown(slot)) parts.Add(OrderRenderer.FullLine(slot.model));
			if (GraphBuilderControls.Shown(reputation)) parts.Add(OrderRenderer.FullLine(reputation.model));
			string rewards = Spoken.Join(parts);
			return rewards == null ? null : Loc.T("choices.orders.rewards", new { rewards });
		}

		/// <summary>The Twitch poll panel of a pick popup: its start button and its status. Shown
		/// only with the game's Twitch integration on.</summary>
		public static void Poll(this GraphBuilder b, BasePollPanel panel) {
			if (!GraphBuilderControls.Shown(panel)) return;
			// The game greys it while any poll runs.
			b.Button(panel.startVoteButton).WithRefusal(() => MB.TwitchPollService.AnyPollActive() ? Loc.T("choices.poll.running") : null);
			b.Text(panel.statusText);
		}
	}
}
