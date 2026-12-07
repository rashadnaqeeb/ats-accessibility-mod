using System.Linq;
using ATSAccessibility.Settings;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// Every registered setting except the keys, as one tree: a group per top category, each ending
	/// with its reset. The second Tab stop resets them all.
	/// </summary>
	public sealed class SettingsScreen: ModScreen {
		public override string Key => "mod.settings";
		public override string ScreenName => Loc.T("mod.settings.title");

		// The key bindings have a screen of their own.
		private static Setting[] Shown()
			=> SettingNodes.Ordered(ModSettings.Root).Where(s => s.Key != KeyBindingsScreen.RootKey).ToArray();

		public override void Build(GraphBuilder b) {
			b.BeginStop("settings");
			foreach (var setting in Shown()) SettingNodes.Emit(b, setting, "set:", ResetIn(b, setting));
			b.BeginStop("reset");
			b.AddItem(ControlId.Structural("set:reset"), GraphNodes.Button(
				() => Loc.T("mod.reset.title", new { what = Loc.T("mod.reset.settings") }),
				() => SettingsReset.Ask(Loc.T("mod.reset.settings"), Shown())));
		}

		/// <summary>The reset button at the end of a category's group.</summary>
		internal static System.Action ResetIn(GraphBuilder b, Setting setting)
			=> () => b.AddItem(ControlId.Structural("reset:" + setting.FullPath), GraphNodes.Button(
				() => Loc.T("mod.reset.title", new { what = setting.Label }),
				() => SettingsReset.Ask(setting.Label, setting)));
	}

	/// <summary>Every registered action with its keys, by category.</summary>
	public sealed class KeyBindingsScreen: ModScreen {
		/// <summary>The settings category that holds the bindings.</summary>
		internal const string RootKey = "bindings";

		public override string Key => "mod.keys";
		public override string ScreenName => Loc.T("mod.keys.title");

		public override void Build(GraphBuilder b) {
			var bindings = ModSettings.Root.Get<CategorySetting>(RootKey);
			if (bindings == null) return;
			b.BeginStop("keys");
			foreach (var category in SettingNodes.Ordered(bindings))
				SettingNodes.Emit(b, category, "key:", SettingsScreen.ResetIn(b, category));
			b.BeginStop("reset");
			b.AddItem(ControlId.Structural("key:reset"), GraphNodes.Button(
				() => Loc.T("mod.reset.title", new { what = Loc.T("mod.reset.keys") }),
				() => SettingsReset.Ask(Loc.T("mod.reset.keys"), bindings)));
		}
	}
}
