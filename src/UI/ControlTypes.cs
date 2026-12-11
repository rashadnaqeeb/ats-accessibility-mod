using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.UI {
	/// <summary>
	/// The control-type registry: each entry is a <see cref="ControlType"/> VALUE: its settings key, the
	/// speak order of its announcement kinds, and the parts common to every control of the type (the
	/// localized role word). A node factory just sets the type and gets the role word, the ordering and
	/// the user's per-type announcement settings for free. The player can turn the role word off
	/// per type or for all.
	/// </summary>
	public static class ControlTypes {
		private static readonly string[] StandardOrder = {
			AnnouncementKinds.Label,
			AnnouncementKinds.Role,
			AnnouncementKinds.Value,
			AnnouncementKinds.Selected,
			AnnouncementKinds.Enabled,
			AnnouncementKinds.Tooltip,
			AnnouncementKinds.Position,
		};

		// The role word "common.role.<key>" for a type key. Made once per key: the live watch asks
		// for the focused node's parts every frame.
		private static NodeAnnouncement[] RoleWord(string key) {
			if (!_roleWords.TryGetValue(key, out var parts))
				_roleWords[key] = parts = new[] { new NodeAnnouncement(() => Loc.T("common.role." + key), kind: AnnouncementKinds.Role) };
			return parts;
		}

		private static readonly System.Collections.Generic.Dictionary<string, NodeAnnouncement[]> _roleWords
			= new System.Collections.Generic.Dictionary<string, NodeAnnouncement[]>();

		public static readonly ControlType Button = new ControlType {
			Key = "button",
			Order = StandardOrder,
			Common = () => RoleWord("button"),
		};

		public static readonly ControlType Toggle = new ControlType {
			Key = "toggle",
			Order = StandardOrder,
			Common = () => RoleWord("toggle"),
		};

		public static readonly ControlType Slider = new ControlType {
			Key = "slider",
			Order = StandardOrder,
			Common = () => RoleWord("slider"),
		};

		/// <summary>One option of a single-select group (a dropdown's options, a choice list).</summary>
		public static readonly ControlType RadioButton = new ControlType {
			Key = "radio_button",
			Order = StandardOrder,
			Common = () => RoleWord("radio_button"),
		};

		/// <summary>A dropdown: value = the current option; activation opens the option list.</summary>
		public static readonly ControlType ComboBox = new ControlType {
			Key = "combo_box",
			Order = StandardOrder,
			Common = () => RoleWord("combo_box"),
		};

		/// <summary>A tab in a tab strip.</summary>
		public static readonly ControlType Tab = new ControlType {
			Key = "tab",
			Order = StandardOrder,
			Common = () => RoleWord("tab"),
		};

		/// <summary>A text field: value = its text; activation starts typing in it.</summary>
		public static readonly ControlType TextField = new ControlType {
			Key = "text_field",
			Order = StandardOrder,
			Common = () => RoleWord("text_field"),
		};

		/// <summary>One binding slot of a key-binding row (label and current combo; rebind and clear).</summary>
		public static readonly ControlType KeyBinding = new ControlType {
			Key = "key_binding",
			Order = StandardOrder,
			Common = () => RoleWord("key_binding"),
		};

		/// <summary>An expandable group header (a tree section). No role word of its own; the announcer
		/// appends the expanded or collapsed state word.</summary>
		public static readonly ControlType Group = new ControlType {
			Key = "group",
			Order = StandardOrder,
		};

		/// <summary>A read-only text line: no role word; typed so its parts are still user-configurable.</summary>
		public static readonly ControlType Text = new ControlType {
			Key = "text",
			Order = StandardOrder,
		};

		/// <summary>Every registered type, for settings registration. New types are added here.</summary>
		public static readonly ControlType[] All = { Button, Toggle, Slider, RadioButton, ComboBox, Tab, TextField, KeyBinding, Group, Text };
	}
}
