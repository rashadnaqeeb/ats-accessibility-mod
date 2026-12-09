using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// The mod menu's Help: the tutorial and the read me, which live on GitHub and no longer come
	/// with the mod. Enter on one opens it in the browser. The key help (the question mark) ends
	/// with the same two.
	/// </summary>
	public sealed class DocsScreen: ModScreen {
		private const string Repo = "https://github.com/rashadnaqeeb/ats-accessibility-mod";
		internal const string TutorialUrl = Repo + "/blob/master/tutorial.md";
		internal const string ReadMeUrl = Repo + "#readme";

		public override string Key => "mod.docs";
		public override string ScreenName => Loc.T("mod.help.menu");

		public override void Build(GraphBuilder b) => AddLinks(b, "docs");

		/// <summary>The two buttons, Tutorial and Read me; the key help ends with them too.</summary>
		internal static void AddLinks(GraphBuilder b, string prefix) {
			b.AddItem(ControlId.Structural(prefix + ":tutorial"),
				GraphNodes.Button(() => Loc.T("mod.docs.tutorial"), () => Open(TutorialUrl)));
			b.AddItem(ControlId.Structural(prefix + ":readme"),
				GraphNodes.Button(() => Loc.T("mod.docs.readme"), () => Open(ReadMeUrl)));
		}

		private static void Open(string url) {
			Tts.Speak(Loc.T("mod.docs.opening"), interrupt: true);
			UnityEngine.Application.OpenURL(url);
		}
	}
}
