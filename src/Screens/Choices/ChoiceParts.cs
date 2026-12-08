using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Model;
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
				if (GraphBuilderControls.Shown(slot) && slot.logic != null)
					// The marker on an objective the settlement cannot meet yet (a building it lacks).
					parts.Add(Spoken.Join(OrderObjectiveRenderer.Summary(new OrderObjective(slot.logic, slot.state)),
						GraphBuilderControls.Shown(slot.warningMarker) ? OrderObjectiveRenderer.Warning(slot.logic) : null));
			return Spoken.Join(parts);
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
			b.Button(panel.startVoteButton);
			b.Text(panel.statusText);
		}
	}
}
