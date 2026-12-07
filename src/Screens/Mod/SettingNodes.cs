using System;
using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.Map.Scanner;
using ATSAccessibility.Settings;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// Declares any part of the settings tree: a category is a group that expands, a leaf is the
	/// control of its type. Nothing here knows a particular setting. The tree is read again on every
	/// render, so a setting added, removed or renamed while the menu is open is simply there.
	///
	/// A setting that follows another until the player overrides it says its value in effect and then
	/// "inherited" or "overridden"; Backspace makes it follow again.
	/// </summary>
	internal static class SettingNodes {
		private const int LargeStep = 5; // Shift and Left or Right: this many steps

		/// <summary>Declare <paramref name="setting"/>, and for a category everything in it.
		/// <paramref name="inGroup"/> runs inside the group of a category, after its settings.</summary>
		public static void Emit(GraphBuilder b, Setting setting, string prefix, Action inGroup = null) {
			if (!setting.Visible) return;
			string id = prefix + setting.Key;
			if (!(setting is CategorySetting category)) {
				var leaf = Leaf(setting, () => setting.Label);
				if (leaf != null) b.AddItem(ControlId.Structural(id), leaf);
				return;
			}
			if (!HasVisibleLeaf(category)) return;
			var only = OnlySwitch(category);
			if (only != null && inGroup == null) {
				b.AddItem(ControlId.Structural(id), Leaf(only, () => category.Label));
				return;
			}
			if (!category.Inline) b.BeginGroup(ControlId.Structural(id), GraphNodes.Group(() => category.Label));
			foreach (var child in Ordered(category)) Emit(b, child, id + ".");
			inGroup?.Invoke();
			if (!category.Inline) b.EndGroup();
		}

		/// <summary>A category's children in menu order.</summary>
		public static List<Setting> Ordered(CategorySetting category)
			=> category.Children.OrderBy(c => c.SortPriority).ToList(); // a stable sort, and a copy

		/// <summary>Whether a category would show anything.</summary>
		public static bool HasVisibleLeaf(CategorySetting category) {
			foreach (var child in category.Children) {
				if (!child.Visible) continue;
				if (!(child is CategorySetting sub) || HasVisibleLeaf(sub)) return true;
			}
			return false;
		}

		// A category that shows nothing but one switch named "enabled" reads as that switch, under the
		// category's name: "Role, off" and not a group "Role" holding "Announce, off".
		private static Setting OnlySwitch(CategorySetting category) {
			Setting found = null;
			foreach (var child in category.Children) {
				if (!child.Visible) continue;
				if (found != null || child.Key != "enabled" || !(child is BoolSetting || child is NullableBoolSetting)) return null;
				found = child;
			}
			return found;
		}

		private static NodeVtable Leaf(Setting setting, Func<string> label) {
			switch (setting) {
				case BindingSetting s: return KeyBindingNodes.Row(s);
				case BoolSetting s: return GraphNodes.Toggle(label, s.Get, () => s.Set(!s.Get()));
				case IntSetting s:
					return GraphNodes.Slider(label, () => s.Get().ToString(),
						(sign, large) => s.Set(s.Get() + Step(sign, large, s.Step)));
				case ChoiceSetting s: return GraphNodes.Dropdown(label, () => s.Current?.Label ?? "", () => Pick(s, label()));
				case StringSetting s:
					var field = GraphNodes.Dropdown(label, () => s.Get().Length == 0 ? Loc.T("common.value.blank") : s.Get(),
						() => ScanPromptScreen.Open(label(), s.Get(), s.Set));
					field.ControlType = ControlTypes.TextField;
					return field;
				case NullableBoolSetting s:
					Func<string> on = () => Inheriting(Loc.T(s.Resolved ? "common.value.on" : "common.value.off"), s);
					var toggle = GraphNodes.Dropdown(label, on, s.ToggleExplicit);
					toggle.ControlType = ControlTypes.Toggle;
					toggle.StateText = on;
					toggle.OnSecondary = s.Reset; // the live value then says the inherited one
					return toggle;
				case NullableIntSetting s:
					var slider = GraphNodes.Slider(label, () => Inheriting(s.Resolved.ToString(), s),
						(sign, large) => s.SetExplicit(s.Resolved + Step(sign, large, s.Step)));
					slider.OnSecondary = s.Reset;
					return slider;
				case NullableChoiceSetting s:
					var choice = GraphNodes.Dropdown(label, () => Inheriting(s.ResolvedLabel ?? s.InheritOption.Label, s), () => Pick(s, label()));
					choice.OnSecondary = s.Reset;
					return choice;
				case ActionSetting s:
					if (s.Value != null) return GraphNodes.Dropdown(label, s.Value, () => s.Run?.Invoke());
					return GraphNodes.Button(label, () => s.Run?.Invoke());
				default:
					return null;
			}
		}

		private static int Step(int sign, bool large, int step) => sign * step * (large ? LargeStep : 1);

		private static string Inheriting(string value, INullableSetting setting)
			=> Loc.T(setting.IsOverridden ? "mod.value.overridden" : "mod.value.inherited", new { value });

		private static void Pick(ChoiceSetting setting, string title) {
			var choices = setting.Choices;
			ChoiceSubmenuScreen.Open(title, choices.Select(c => c.Label).ToList(), IndexOf(choices, setting.ValueId),
				i => setting.Set(choices[i].Id));
		}

		// The first option is to inherit.
		private static void Pick(NullableChoiceSetting setting, string title) {
			var choices = setting.Choices;
			var labels = new List<string> { setting.InheritOption.Label };
			labels.AddRange(choices.Select(c => c.Label));
			ChoiceSubmenuScreen.Open(title, labels, setting.IsOverridden ? IndexOf(choices, setting.LocalValue) + 1 : 0, i => {
				if (i == 0) setting.Reset();
				else setting.SetExplicit(choices[i - 1].Id);
			});
		}

		private static int IndexOf(IReadOnlyList<Choice> choices, string id) {
			for (int i = 0; i < choices.Count; i++)
				if (choices[i].Id == id) return i;
			return -1;
		}
	}
}
