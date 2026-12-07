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
	/// What the pick screens share: the words for the slots every one of them is made of (a good
	/// with its amount, an effect, an order's objectives), a line over a slot that is not a
	/// control, and a press that says what it did.
	///
	/// Everything here reads the live slot it is handed at the moment of speaking.
	/// </summary>
	internal static class ChoiceParts {
		/// <summary>The parts that have something to say, joined as a spoken list.</summary>
		public static string Join(IEnumerable<string> parts) {
			var said = new List<string>();
			foreach (string part in parts)
				if (!string.IsNullOrWhiteSpace(part)) said.Add(part.Trim());
			return said.Count == 0 ? null : string.Join(", ", said);
		}

		/// <summary>"10 Planks": the good a slot shows, with the amount on its counter (a price of
		/// nothing reads "0 Amber", as the slot shows it).</summary>
		public static string Good(GoodSlot slot) {
			var good = slot.good;
			if (good.IsNone()) return null;
			return GameData.Amount(good.amount, MB.Settings.GetGood(good.name).displayName.Text);
		}

		/// <summary>The goods of the shown slots: "10 Planks, 5 Berries".</summary>
		public static string Goods(IEnumerable<GoodSlot> slots) {
			var parts = new List<string>();
			foreach (var slot in slots)
				if (GraphBuilderControls.Shown(slot)) parts.Add(Good(slot));
			return Join(parts);
		}

		/// <summary>An effect as a slot shows it: its name and the amount written on its icon
		/// ("Box of Tools: 6"), in the words of the effect's own page.</summary>
		public static string Effect(EffectModel model) => OrderRenderer.RewardLine(model);

		/// <summary>The effects of the shown slots, as a spoken list.</summary>
		public static string Effects(IEnumerable<EffectSlot> slots) {
			var parts = new List<string>();
			foreach (var slot in slots)
				if (GraphBuilderControls.Shown(slot)) parts.Add(Effect(slot.model));
			return Join(parts);
		}

		/// <summary>An order's objectives as its shown objective slots hold them, each with its
		/// progress when the order is running and what is in storage.</summary>
		public static string Objectives(IEnumerable<ObjectiveSlot> slots) {
			var parts = new List<string>();
			foreach (var slot in slots)
				if (GraphBuilderControls.Shown(slot) && slot.logic != null)
					parts.Add(OrderObjectiveRenderer.Summary(new OrderObjective(slot.logic, slot.state)));
			return Join(parts);
		}

		/// <summary>Every shown, non-empty text under an object, joined.</summary>
		public static string Texts(Component root) {
			var parts = new List<string>();
			foreach (var text in root.GetComponentsInChildren<TMP_Text>(false))
				if (GraphBuilderControls.Shown(text)) parts.Add(text.text);
			return Join(parts);
		}

		/// <summary>The popup's own title text. The game's popups keep it as a plain child of their
		/// content object ("HeaderText" in most, "Header" in a few) and in no field, so it is found
		/// by that name. Null when the popup has none.</summary>
		public static TMP_Text Header(Popup popup, string name = "HeaderText") {
			var header = popup.content != null ? popup.content.Find(name) : null;
			return header != null ? header.GetComponent<TMP_Text>() : null;
		}

		/// <summary>The speech bubble of a pick popup as one line: who speaks, their title, what
		/// they say. <paramref name="bubble"/> is the object that holds those texts.</summary>
		/// <param name="popup">Some pick popups carry an "Info" icon whose tooltip explains the
		/// pick; it is no field of theirs, so it is found by that name. Space on the line reads it.</param>
		public static void Dialogue(this GraphBuilder b, Component bubble, Popup popup = null) {
			if (bubble == null) return;
			var node = b.LineOf(bubble, () => Texts(bubble));
			var info = popup != null && popup.content != null ? popup.content.Find("Info") : null;
			if (info != null) node.WithDetails(Details.OfControl(info));
		}

		/// <summary>The same for a popup that keeps no reference to its bubble: it is the child
		/// of the content object with this name.</summary>
		public static void Dialogue(this GraphBuilder b, Popup popup, string name)
			=> b.Dialogue(popup.content != null ? popup.content.Find(name) : null, popup);

		/// <summary>A popup's close button. Most are a cross with no text and no tooltip, which
		/// nothing would name: those read "Close".</summary>
		public static NodeVtable Close(this GraphBuilder b, Component button)
			=> b.Button(button, () => ControlLabels.Of(button) ?? Loc.T("common.action.close"));

		/// <summary>The identity of a node that stands for a whole slot, whichever of the slot's
		/// controls it presses at the moment: focus stays on the slot when the game swaps what is
		/// inside it.</summary>
		public static ControlId Id(Component slot) => ControlId.Referenced(slot, "choices:slot:" + slot.GetInstanceID());

		/// <summary>A line of text that stands for a game object (a slot that is not a control),
		/// under that object's identity. Skipped while the object is hidden.</summary>
		public static NodeVtable LineOf(this GraphBuilder b, Component owner, Func<string> text) {
			var node = GraphNodes.Text(text);
			if (GraphBuilderControls.Shown(owner) && !string.IsNullOrWhiteSpace(text())) b.AddItem(Id(owner), node);
			return node;
		}

		/// <summary>A good slot as a line: "10 Planks", with the good's details.</summary>
		public static NodeVtable Good(this GraphBuilder b, GoodSlot slot)
			=> b.LineOf(slot, () => Good(slot)).WithDetails(Details.Of(() => slot.good));

		/// <summary>An effect slot as a line: its name and amount, with the effect's details.</summary>
		public static NodeVtable Effect(this GraphBuilder b, EffectSlot slot)
			=> b.LineOf(slot, () => Effect(slot.model)).WithDetails(Details.Of(() => slot.model));

		/// <summary>Add the price a good slot shows after the name: "Reroll, 10 Amber".</summary>
		public static NodeVtable WithPrice(this NodeVtable node, GoodSlot price)
			=> node.WithValue(() => GraphBuilderControls.Shown(price) ? Good(price) : null);

		/// <summary>Make Enter on a node click <paramref name="control"/> and then say what came
		/// of it. <paramref name="result"/> is asked only after a click the control took; a
		/// refused click says "Unavailable" as everywhere.</summary>
		public static NodeVtable WithResult(this NodeVtable node, Component control, Func<string> result)
			=> node.WithResult(control, () => null, _ => result());

		/// <summary>The same for a result that names something the click does away with:
		/// <paramref name="before"/> is read just before the click and handed to
		/// <paramref name="result"/>.</summary>
		public static NodeVtable WithResult(this NodeVtable node, Component control, Func<string> before, Func<string, string> result) {
			bool pressed = false;
			string was = null;
			node.OnActivate = () => {
				was = before();
				pressed = Press.Left(control);
				if (!pressed) ControlNodes.Refuse();
			};
			node.StateText = () => pressed ? result(was) : null;
			return node;
		}

		/// <summary>
		/// Make Enter on an option's node click its pick button and say what was picked. The game
		/// then either closes the popup or fills the same slots with the next pick; in the second
		/// case the option now under the focus is read after it, unless the next pick has fewer
		/// options and this slot is gone. Nothing is said when the click changed nothing (the
		/// cornerstone pick waiting for the limit popup).
		/// </summary>
		/// <param name="slot">The option's slot, which the game hides when it is not used.</param>
		/// <param name="shown">Whether the popup is still up.</param>
		/// <param name="offer">Everything on offer, as text, to tell that the game moved on to
		/// another pick. (This slot alone will not do: the next pick may put the same option in
		/// it.) Null for a popup that always closes on a pick.</param>
		/// <param name="name">The option's name.</param>
		/// <param name="line">The option as it is read on arrival.</param>
		/// <param name="first">The pick button of the first option now shown, for the popups whose
		/// next pick can have fewer options: when this slot is gone focus moves there, and it is
		/// read after the result.</param>
		public static NodeVtable WithPick(this NodeVtable node, Component button, Component slot, Func<bool> shown, Func<string> offer,
			Func<string> name, Func<string> line, Func<Component> first = null) {
			bool pressed = false;
			string was = null;
			string picked = null;
			node.OnActivate = () => {
				was = offer?.Invoke();
				picked = name();
				pressed = Press.Left(button);
				if (!pressed) ControlNodes.Refuse();
				else if (first != null && shown() && !GraphBuilderControls.Shown(slot)) {
					var next = first();
					if (next != null) Navigation.FocusNode(ControlNodes.Id(next));
				}
			};
			node.StateText = () => {
				if (!pressed) return null;
				if (!shown() || !GraphBuilderControls.Shown(slot)) return Loc.T("choices.picked", new { name = picked });
				if (offer == null || offer() == was) return null;
				return Loc.T("choices.picked_next", new { name = picked, next = line() });
			};
			return node;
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
