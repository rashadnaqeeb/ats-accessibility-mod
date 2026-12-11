using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// The mod's menu, on Ctrl+M from anywhere: settings, key bindings, and help, which offers the
	/// tutorial and the read me (<see cref="DocsScreen"/>). Each entry opens as a
	/// child screen; Ctrl+M again closes the whole thing from any depth.
	/// </summary>
	public sealed class ModMenuScreen: ModScreen {
		private static bool _open;

		/// <summary>Under the loading screen nothing is shown: a menu opened there would pop up later by
		/// itself.</summary>
		internal static bool CanOpen => ScreenManager.Suspended == null || !ScreenManager.Suspended();

		public static void Toggle() {
			if (_open) {
				Reset();
			} else if (CanOpen) {
				_open = true;
			}
			HelpScreen.CloseHelp();
		}

		internal static void Reset() {
			_open = false;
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
				GraphNodes.Button(() => Loc.T("mod.help.menu"), () => PushChild(new DocsScreen())));
			b.AddItem(ControlId.Structural("mod:version"),
				GraphNodes.Text(() => Loc.T("mod.menu.version", new { name = Main.Name, version = Main.Version })));
		}
	}
}
