using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// The keys that were live when the player asked (<see cref="KeyHelp"/>): one Tab stop per input
	/// category, one line per action. The question mark opens and closes it over anything; the mod menu opens
	/// another instance as a child, for the screen under the menu.
	/// </summary>
	public sealed class HelpScreen: ModScreen {
		private static List<KeyHelp.Section> _live; // null while the question mark's help is closed

		private readonly List<KeyHelp.Section> _given;

		/// <summary>The question mark's help, registered with the screen manager.</summary>
		public HelpScreen() { }

		/// <summary>The mod menu's help, with the keys it captured.</summary>
		internal HelpScreen(List<KeyHelp.Section> keys) {
			_given = keys;
		}

		/// <summary>What the question mark's help is showing; null while it is closed.</summary>
		internal static List<KeyHelp.Section> Live => _live;

		public static void Toggle() => _live = _live == null && ModMenuScreen.CanOpen ? KeyHelp.Capture() : null;
		public static void CloseHelp() => _live = null;

		public override string Key => "mod.help";
		public override string ScreenName => Loc.T("mod.help.title");
		public override int Layer => Layers.Mod + 10; // over the mod menu
		public override bool IsActive() => _given == null && _live != null;

		public override void OnPop() {
			if (_given == null) CloseHelp(); // a loading screen took it down: it does not come back
		}

		protected override void Close() {
			if (ParentScreen != null) base.Close();
			else CloseHelp();
		}

		public override void Build(GraphBuilder b) {
			var sections = _given ?? _live;
			if (sections == null) return;
			for (int i = 0; i < sections.Count; i++) {
				b.BeginStop("help:" + i).PushContext(sections[i].Title);
				for (int j = 0; j < sections[i].Lines.Count; j++) {
					string line = sections[i].Lines[j];
					b.AddItem(ControlId.Structural("help:" + i + ":" + j), GraphNodes.Text(() => line));
				}
				b.PopContext();
			}
			// The list itself closes with Escape, which none of the lines above says.
			var back = Input.InputManager.Find("ui.back");
			if (back != null) {
				b.BeginStop("help:close");
				b.AddItem(ControlId.Structural("help:close"),
					GraphNodes.Text(() => Loc.T("mod.help.line", new { action = Loc.T("mod.help.close"), keys = back.BindingsDisplay })));
			}
		}
	}
}
