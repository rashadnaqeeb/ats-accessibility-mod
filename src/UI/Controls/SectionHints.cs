using System;
using Eremite.View.HUD;
using UnityEngine;

namespace ATSAccessibility.UI.Controls {
	/// <summary>
	/// The game's explanation of a part of a view: the question mark on a panel's box. It goes to
	/// <see cref="Graph.GraphBuilder.PushContext"/> as the section's hint, spoken after the control
	/// focus lands on when the player enters the section. The prefabs keep it as a child with no
	/// field pointing at it, so it is found by name.
	/// </summary>
	public static class SectionHints {
		/// <summary>The hint of a part, or null when the game has none for it.</summary>
		public static Func<string> Of(Component part) {
			var trigger = Trigger(part);
			return trigger == null ? (Func<string>)null : () => trigger != null && !string.IsNullOrEmpty(trigger.descKey) ? trigger.GetDesc() : null;
		}

		private static SimpleTooltipTrigger Trigger(Component part) {
			if (part == null) return null;
			foreach (Transform child in part.transform) {
				if (child.name == "TooltipTrigger" || child.name == "Info") {
					var own = child.GetComponent<SimpleTooltipTrigger>();
					if (own != null) return own;
				}
				if (!child.name.StartsWith("BG", StringComparison.Ordinal)) continue;
				var inner = child.Find("TooltipTrigger");
				var trigger = inner != null ? inner.GetComponent<SimpleTooltipTrigger>() : null;
				if (trigger != null) return trigger;
			}
			return null;
		}
	}
}
