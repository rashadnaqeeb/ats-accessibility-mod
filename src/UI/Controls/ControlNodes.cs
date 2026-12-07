using System;
using System.Collections.Generic;
using ATSAccessibility.UI.Graph;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ATSAccessibility.UI.Controls {
	/// <summary>
	/// Graph nodes over the game's live controls. Each node reads its control at the moment of
	/// speaking and activates it with a real click (<see cref="Press"/>); none keeps a copy of
	/// the control's state.
	/// </summary>
	public static class ControlNodes {
		/// <summary>The text a sighted player reads on a control: its first shown, non-empty text.
		/// Null when it shows none (an icon button).</summary>
		public static string LabelOf(Component control) {
			if (control == null) return null;
			foreach (var text in control.GetComponentsInChildren<TMP_Text>(false))
				if (!string.IsNullOrWhiteSpace(text.text)) return TextUtil.StripRichText(text.text);
			return null;
		}

		/// <summary>A Unity <see cref="UnityEngine.UI.Button"/>. Enter clicks it. The label is the
		/// button's own text unless <paramref name="label"/> gives another source (an icon button
		/// named by its tooltip). <paramref name="details"/>, when given, is what Space reads.</summary>
		public static NodeVtable Button(Button button, Func<string> label = null, Func<string> details = null) {
			var node = GraphNodes.Button(label ?? (() => LabelOf(button)), () => Press.Left(button), () => Press.CanPress(button));
			if (details != null) node.OnDetails = () => Tts.Speak(details(), interrupt: true);
			return node;
		}

		/// <summary>The same node with a live value spoken after the label ("Change Profile, Default").</summary>
		public static NodeVtable Button(Button button, Func<string> label, Func<string> value, Func<string> details) {
			var node = Button(button, label, details);
			node.Announcements = new List<NodeAnnouncement>(node.Announcements) { GraphNodes.ValuePart(value) };
			return node;
		}
	}
}
