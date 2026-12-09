using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// The keys that were live when the player asked (<see cref="KeyHelp"/>): one Tab stop per input
	/// category, one line per action. The question mark opens and closes it over anything.
	/// </summary>
	public sealed class HelpScreen: ModScreen {
		private static List<KeyHelp.Section> _live; // null while the question mark's help is closed

		public static void Toggle() => _live = _live == null && ModMenuScreen.CanOpen ? KeyHelp.Capture() : null;
		public static void CloseHelp() => _live = null;

		public override string Key => "mod.help";
		public override string ScreenName => Loc.T("mod.help.title");
		public override int Layer => Layers.Mod + 10; // over the mod menu
		public override bool IsActive() => _live != null;

		public override void OnPop() => CloseHelp(); // a loading screen took it down: it does not come back

		protected override void Close() => CloseHelp();

		public override void Build(GraphBuilder b) {
			var sections = _live;
			if (sections == null) return;
			// One list: each category a closed group, which Right opens and typing searches inside.
			for (int i = 0; i < sections.Count; i++) {
				string title = sections[i].Title;
				var header = GraphNodes.Group(() => title);
				header.SearchInside = true;
				b.BeginGroup(ControlId.Structural("help:" + i), header);
				for (int j = 0; j < sections[i].Lines.Count; j++) {
					string line = sections[i].Lines[j];
					b.AddItem(ControlId.Structural("help:" + i + ":" + j), GraphNodes.Text(() => line));
				}
				b.EndGroup();
			}
			// The list itself closes with Escape, which none of the lines above says.
			var back = Input.InputManager.Find("ui.back");
			if (back != null)
				b.AddItem(ControlId.Structural("help:close"),
					GraphNodes.Text(() => Loc.T("mod.help.line", new { action = Loc.T("mod.help.close"), keys = back.BindingsDisplay })));
			// Last, the mod's tutorial and read me, as the mod menu's Help offers them.
			DocsScreen.AddLinks(b, "help");
		}
	}
}
