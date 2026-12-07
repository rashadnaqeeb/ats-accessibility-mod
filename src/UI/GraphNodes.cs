using System;
using System.Collections.Generic;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.UI {
	/// <summary>
	/// Game-agnostic node factories: assemble <see cref="NodeVtable"/>s with the shared spoken
	/// conventions (the label first, the role word from the control type, "disabled", "selected",
	/// "n of m"). Every behavior is a closure the caller supplies, so these know nothing of the game:
	/// a screen passes a closure that presses the live control (<see cref="Controls.Press"/>) or sets
	/// it, and reads labels and values live. The factories for the game's own controls live in
	/// <c>src/UI/Controls</c> and build on these.
	///
	/// Details (Space, F1) are not a factory parameter: set <see cref="NodeVtable.OnDetails"/> on the
	/// returned vtable.
	/// </summary>
	public static class GraphNodes {
		/// <summary>An "index of count" part. Off by default (terse speech); the builder also stamps
		/// positions automatically for list items, so most screens never need this.</summary>
		public static NodeAnnouncement Position(int index, int count)
			=> new NodeAnnouncement(() => Loc.T("common.nav.position", new { index, count }), kind: AnnouncementKinds.Position);

		/// <summary>The label part (always first in the standard order).</summary>
		public static NodeAnnouncement LabelPart(Func<string> label)
			=> new NodeAnnouncement(label, kind: AnnouncementKinds.Label);

		/// <summary>A value part ("on", "12", the current option). LIVE by default, so a value that
		/// changes while focused is spoken.</summary>
		public static NodeAnnouncement ValuePart(Func<string> value, bool live = true)
			=> new NodeAnnouncement(value, live: live, kind: AnnouncementKinds.Value);

		/// <summary>The disabled-state part: silent while enabled, "disabled" otherwise. LIVE, so a
		/// control graying out under focus announces it.</summary>
		public static NodeAnnouncement DisabledPart(Func<bool> enabled)
			=> new NodeAnnouncement(() => enabled == null || enabled() ? null : Loc.T("common.state.disabled"),
				live: true, kind: AnnouncementKinds.Enabled);

		/// <summary>The selected-state part: "selected" when selected, silent otherwise. LIVE, so a
		/// selection moving under focus announces it.</summary>
		public static NodeAnnouncement SelectedPart(Func<bool> selected)
			=> new NodeAnnouncement(() => selected != null && selected() ? Loc.T("common.state.selected") : null,
				live: true, kind: AnnouncementKinds.Selected);

		/// <summary>A spoken description read after the value ("what this setting does"). Its kind is
		/// <see cref="AnnouncementKinds.Tooltip"/>, so the player can turn it off.</summary>
		public static NodeAnnouncement TooltipPart(Func<string> description)
			=> new NodeAnnouncement(description, kind: AnnouncementKinds.Tooltip);

		/// <summary>A plain read-only text line (a body paragraph, a status line).</summary>
		public static NodeVtable Text(Func<string> text) => new NodeVtable {
			ControlType = ControlTypes.Text,
			Announcements = new[] { LabelPart(text) },
		};

		/// <summary>A heading line ("text, heading"; the word "heading" is a role word, off by default).</summary>
		public static NodeVtable Heading(Func<string> text) => new NodeVtable {
			ControlType = ControlTypes.Text,
			Announcements = new List<NodeAnnouncement> {
				LabelPart(text),
				new NodeAnnouncement(() => Loc.T("common.role.heading"), kind: AnnouncementKinds.Role),
			},
			SearchText = text,
		};

		/// <summary>A push button: "label[, button][, disabled]". Enter runs <paramref name="activate"/>
		/// (typically a press of the live control). A disabled button still runs it when
		/// <paramref name="pressWhenDisabled"/> is true, so a game button that answers a refused click
		/// with its own failed-click sound gets the click; otherwise Enter on it does nothing.</summary>
		public static NodeVtable Button(Func<string> label, Action activate, Func<bool> enabled = null,
			NodeAnnouncement position = null, bool pressWhenDisabled = false) {
			var anns = new List<NodeAnnouncement> {
				LabelPart(label),
				DisabledPart(enabled),
			};
			if (position != null) anns.Add(position);
			return new NodeVtable {
				ControlType = ControlTypes.Button,
				Announcements = anns,
				SearchText = label,
				OnActivate = () => {
					if (!pressWhenDisabled && enabled != null && !enabled()) return;
					activate?.Invoke();
				},
			};
		}

		/// <summary>A checkbox over any boolean ("label[, toggle], on/off[, disabled]"). Enter flips it
		/// through <paramref name="onToggle"/> and speaks the new value at once (StateText); for a
		/// toggle whose effect settles later in the game, pass <paramref name="announceOnActivate"/>
		/// false and the live value part speaks the settled state. The value part is LIVE, so a
		/// game-driven flip under focus announces itself.</summary>
		public static NodeVtable Toggle(Func<string> label, Func<bool> isChecked, Action onToggle,
			Func<bool> enabled = null, NodeAnnouncement position = null, bool announceOnActivate = true) {
			Func<string> value = () => Loc.T(isChecked != null && isChecked() ? "common.value.on" : "common.value.off");
			var anns = new List<NodeAnnouncement> {
				LabelPart(label),
				// Always LIVE. Safe alongside the synchronous StateText: activation rebaselines the
				// live watch after speaking.
				ValuePart(value),
				DisabledPart(enabled),
			};
			if (position != null) anns.Add(position);
			return new NodeVtable {
				ControlType = ControlTypes.Toggle,
				Announcements = anns,
				SearchText = label,
				StateText = announceOnActivate ? value : null,
				OnActivate = () => {
					if (enabled != null && !enabled()) return;
					onToggle?.Invoke();
				},
			};
		}

		/// <summary>A number the player changes ("label[, slider], value[, disabled][, description]").
		/// Plus and Minus call <paramref name="adjust"/> with a sign of +1 or -1 and large = true with
		/// Shift; Left and Right do the same outside a table. The value is spoken after each step.</summary>
		public static NodeVtable Slider(Func<string> label, Func<string> value, Action<int, bool> adjust,
			Func<bool> enabled = null, Func<string> description = null, NodeAnnouncement position = null) {
			var anns = new List<NodeAnnouncement> {
				LabelPart(label),
				ValuePart(value),
				DisabledPart(enabled),
			};
			if (description != null) anns.Add(TooltipPart(description));
			if (position != null) anns.Add(position);
			return new NodeVtable {
				ControlType = ControlTypes.Slider,
				Announcements = anns,
				SearchText = label,
				StateText = value, // spoken (interrupting) after each step: key-repeat friendly
				OnAdjust = (sign, large) => {
					if (enabled != null && !enabled()) return;
					adjust?.Invoke(sign, large);
				},
			};
		}

		/// <summary>One option of a single-select group ("label[, radio button][, selected]"): a
		/// dropdown option, a choice in a list. Enter selects it.</summary>
		public static NodeVtable ChoiceOption(Func<string> label, Func<bool> selected, Action select,
			NodeAnnouncement position = null) {
			var anns = new List<NodeAnnouncement> {
				LabelPart(label),
				SelectedPart(selected),
			};
			if (position != null) anns.Add(position);
			return new NodeVtable {
				ControlType = ControlTypes.RadioButton,
				Announcements = anns,
				SearchText = label,
				OnActivate = () => select?.Invoke(),
			};
		}

		/// <summary>A dropdown ("label[, combo box], current option[, disabled]"): Enter opens the option
		/// list (usually <see cref="Screens.ChoiceSubmenuScreen.Open"/>). Deliberately not a Left/Right
		/// adjust, since in a tree those collapse and ascend. The value part is LIVE, so returning from
		/// the list with a new pick announces it.</summary>
		public static NodeVtable Dropdown(Func<string> label, Func<string> value, Action openList,
			Func<bool> enabled = null, Func<string> description = null, NodeAnnouncement position = null) {
			var anns = new List<NodeAnnouncement> {
				LabelPart(label),
				ValuePart(value),
				DisabledPart(enabled),
			};
			if (description != null) anns.Add(TooltipPart(description));
			if (position != null) anns.Add(position);
			return new NodeVtable {
				ControlType = ControlTypes.ComboBox,
				Announcements = anns,
				SearchText = label,
				OnActivate = () => {
					if (enabled != null && !enabled()) return;
					openList?.Invoke();
				},
			};
		}

		/// <summary>A tab ("label[, tab][, selected]"): Enter selects it and says "selected" at once.</summary>
		public static NodeVtable Tab(Func<string> label, Func<bool> selected, Action select,
			NodeAnnouncement position = null) {
			var anns = new List<NodeAnnouncement> {
				LabelPart(label),
				SelectedPart(selected),
			};
			if (position != null) anns.Add(position);
			return new NodeVtable {
				ControlType = ControlTypes.Tab,
				Announcements = anns,
				SearchText = label,
				StateText = () => selected != null && selected() ? Loc.T("common.state.selected") : null,
				OnActivate = () => select?.Invoke(),
			};
		}

		/// <summary>An expandable group header (a tree section): label only; the announcer appends the
		/// expanded or collapsed state word. Use with <see cref="GraphBuilder.BeginGroup"/>.</summary>
		public static NodeVtable Group(Func<string> label) => new NodeVtable {
			ControlType = ControlTypes.Group,
			Announcements = new[] { LabelPart(label) },
			SearchText = label,
		};
	}
}
