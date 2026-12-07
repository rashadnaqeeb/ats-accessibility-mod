using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// The mod's menu, on Ctrl+M from anywhere: settings, key bindings, help. Each entry opens as a
	/// child screen; Ctrl+M again closes the whole thing from any depth.
	/// </summary>
	public sealed class ModMenuScreen: ModScreen {
		private static bool _open;
		// The keys that were live when the menu opened: inside it, "help" means the screen the player
		// came from, not the menu.
		private static List<KeyHelp.Section> _keys;

		/// <summary>Under the loading screen nothing is shown: a menu opened there would pop up later by
		/// itself.</summary>
		internal static bool CanOpen => ScreenManager.Suspended == null || !ScreenManager.Suspended();

		public static void Toggle() {
			if (_open) {
				Reset();
			} else if (CanOpen) {
				_open = true;
				_keys = HelpScreen.Live ?? KeyHelp.Capture(); // over the key help: the screen under that
			}
			HelpScreen.CloseHelp();
		}

		internal static void Reset() {
			_open = false;
			_keys = null;
		}

		public override string Key => "mod.menu";
		public override string ScreenName => Loc.T("mod.menu.title");
		public override int Layer => Layers.Mod;
		public override bool IsActive() => _open;
		protected override void Close() => Reset();
		public override void OnPop() => Reset(); // a loading screen took it down: it does not come back

		public override void Build(GraphBuilder b) {
			b.AddItem(ControlId.Structural("mod:settings"),
				GraphNodes.Button(() => Loc.T("mod.settings.title"), () => PushChild(new SettingsScreen())));
			b.AddItem(ControlId.Structural("mod:keys"),
				GraphNodes.Button(() => Loc.T("mod.keys.title"), () => PushChild(new KeyBindingsScreen())));
			b.AddItem(ControlId.Structural("mod:help"),
				GraphNodes.Button(() => Loc.T("mod.help.menu"), () => PushChild(new HelpScreen(_keys))));
			b.AddItem(ControlId.Structural("mod:version"),
				GraphNodes.Text(() => Loc.T("mod.menu.version", new { version = Main.Version })));
		}
	}
}
