using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.BuildingsService {
	/// <summary>Node helpers of this area.</summary>
	internal static class ServiceNodes {
		// The frame Enter started an edit or a step was refused: that speaks for itself, so the
		// value stays quiet on that frame.
		private static int _quietFrame = -1;

		/// <summary>A number in one of the game's fields: Left and Right step it
		/// (<paramref name="step"/> returns false when the game refuses), Enter types into the
		/// field. <paramref name="usable"/> is for what blocks the row besides the field itself. The value is read on arrival and after each step, not watched: typing already
		/// speaks every change.</summary>
		public static NodeVtable Number(Func<string> name, Func<string> value, TMP_InputField field, Func<int, bool, bool> step, Func<bool> usable = null) {
			Func<bool> open = () => (usable == null || usable()) && Press.CanPress(field);
			return new NodeVtable {
				ControlType = ControlTypes.Slider,
				Announcements = new List<NodeAnnouncement> {
					GraphNodes.LabelPart(name),
					GraphNodes.ValuePart(value, live: false),
					GraphNodes.DisabledPart(() => (usable == null || usable()) && Press.Usable(field)),
				},
				SearchText = name,
				StateText = () => _quietFrame == Time.frameCount ? null : value(),
				OnAdjust = (sign, large) => {
					if (open() && step(sign, large)) return;
					_quietFrame = Time.frameCount;
					ControlNodes.Refuse();
				},
				OnActivate = () => {
					_quietFrame = Time.frameCount;
					if (!open() || !TextEntry.Begin(field, name)) ControlNodes.Refuse();
				},
			}.AlsoRole(ControlTypes.TextField);
		}
	}
}
