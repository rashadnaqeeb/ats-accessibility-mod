using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite.Controller;
using Eremite.View;
using Eremite.View.DLCs;
using Eremite.View.Menu;
using Eremite.View.Popups;
using Eremite.View.Popups.Demo;
using Eremite.View.SaveSupport;
using Eremite.View.Twitch;
using Eremite.Voting;

namespace ATSAccessibility.Screens.Common {
	/// <summary>Screens, input and settings shared across the game: the main menu, the options,
	/// the game and world map menus, the yes or no popup, and the notices and save repair popups
	/// that are only a message with buttons.</summary>
	internal static class CommonRegistration {
		public static void RegisterScreens() {
			// While the game shows a popup that no screen covers, the screens under it stand aside.
			ScreenManager.Floor = PopupScreens.Floor;

			ScreenManager.Register(new MainMenuScreen());
			ScreenManager.Register(new OptionsScreen());
			ScreenManager.Register(new KeyBindingPromptScreen());
			ScreenManager.Register(new ErrorScreen());
			ScreenManager.Register(new ReportScreen());
			ScreenManager.Register(new CreditsScreen());

			// The game's small widgets that take over the pointer, whoever opens them.
			ScreenManager.Register(new GoodsMenuScreen());
			ScreenManager.Register(new IngredientsMenuScreen());
			ScreenManager.Register(new RadialMenuScreen());
			ScreenManager.Register(new StorageGoodScreen());
			ScreenManager.Register(new BuildingListScreen());

			// The game's one yes or no popup: its title is the screen's name, focus lands on the
			// question, and Escape is Cancel.
			ScreenManager.Register(new DecisionScreen());

			// The menus behind Escape in a settlement and on the world map.
			// Only the menu itself is read: the game menu's content object also holds two HUD panels.
			// The game hides the menu while the options are open and shows it again after, so the
			// menu keeps its place for that time. Opened afresh it starts at the top.
			ScreenManager.Register(new PopupScreen<GameMenuPopup>(titleKey: "common.gamemenu.title",
				close: p => p.closeButton, content: p => p.closeButton.transform.parent, keepPlace: OptionsOpen));
			ScreenManager.Register(new PopupScreen<WorldMenuPopup>(titleKey: "common.worldmenu.title",
				close: p => p.closeButton, content: p => p.closeButton.transform.parent, keepPlace: OptionsOpen));

			// Notices the game shows from the main menu.
			ScreenManager.Register(new RoadmapScreen());
			ScreenManager.Register(new UpdatesScreen());
			ScreenManager.Register(new PopupScreen<VotingPopup>());
			ScreenManager.Register(new PopupScreen<EarlyAccessPopup>());
			ScreenManager.Register(new PopupScreen<EarlyAccessEventPopup>());
			ScreenManager.Register(new PopupScreen<DemoAdPopup>());
			ScreenManager.Register(new PopupScreen<DemoLandingPopup>());
			ScreenManager.Register(new PopupScreen<ExperimentalLandingPopup>());
			ScreenManager.Register(new PopupScreen<DevPasswordPopup>());
			ScreenManager.Register(new PopupScreen<DLCLandingPopup>(title: p => p.headerText));
			ScreenManager.Register(new PopupScreen<DLCDowngradePopup>());

			// Save trouble and its repair offers.
			ScreenManager.Register(new PopupScreen<SaveCorruptionPopup>());
			ScreenManager.Register(new PopupScreen<SaveUpgradeDecisionPopup>(title: p => p.header));
			ScreenManager.Register(new PopupScreen<GameSaveSupportPopup>());
			ScreenManager.Register(new PopupScreen<MetaSaveSupportPopup>());
			ScreenManager.Register(new PopupScreen<WorldSaveSupportPopup>());
			ScreenManager.Register(new PopupScreen<CapitalSaveSupportPopup>());
			ScreenManager.Register(new PopupScreen<SaveIOErrorPopup>());
			ScreenManager.Register(new PopupScreen<TwitchErrorPopup>());
		}

		// The game hides a menu while the options opened from it are up, and shows it again after.
		private static bool OptionsOpen() {
			foreach (var popup in PopupScreens.Shown)
				if (popup is Eremite.View.Popups.GameMenu.OptionsPopup) return true;
			return false;
		}

		public static void RegisterInput() { }
		public static void RegisterSettings() { }
	}
	/// <summary>
	/// The game's question with Yes and No. Enter on the question itself answers Yes, so that a
	/// player who knows it presses Enter once more. Not where Yes deletes a profile's progress.
	/// </summary>
	public sealed class DecisionScreen: PopupScreen<DecisionPopup> {
		public DecisionScreen() : base(title: p => p.titleText, close: p => p.cancelButton) { }

		public override ControlId DefaultOption => View == null || Deletes(View.titleText.text) ? null : ControlNodes.Id(View.confirmButton);

		private static bool Deletes(string title) {
			if (title == UI.Tooltips.GameData.Text("GameUI_GameMenu_ResetProgress_PopupHeader")) return true;
			// "Do you want to remove this profile: {0}?"
			string[] remove = UI.Tooltips.GameData.Text("GameUI_GameMenu_RemoveProfile_PopupHeader").Split(new[] { "{0}" }, System.StringSplitOptions.None);
			return title.StartsWith(remove[0], System.StringComparison.Ordinal) && title.EndsWith(remove[remove.Length - 1], System.StringComparison.Ordinal);
		}
	}


	/// <summary>
	/// The game's error message (a save that would not load): not a popup, it sits on the game's
	/// persistent controller and is shown by switching its object on. Its header is the screen's
	/// name; the message and its two buttons follow. It offers no way back, so Escape does nothing.
	/// </summary>
	public sealed class ErrorScreen: ViewScreen<ErrorPopup> {
		public override int Layer => Layers.Overlay;

		protected override ErrorPopup Locate() {
			var controller = MainController.Instance as MainController;
			return controller != null && controller.refs != null ? controller.refs.errorPopup : null;
		}

		protected override bool IsShown(ErrorPopup view) => view.gameObject.activeInHierarchy;
		protected override string Title(ErrorPopup view) => view.header.text;
		protected override UnityEngine.Component CloseControl(ErrorPopup view) => null;

		protected override void Build(GraphBuilder b, ErrorPopup view) {
			b.Text(view.desc);
			b.Button(view.newGameButton);
			b.Button(view.menuButton);
		}
	}

	/// <summary>
	/// The game's feedback form (F11, or Feedback in the game and world map menus): not a popup.
	/// Its controller switches the form on and locks the game's input while it is up. The form,
	/// the "submitting" notice and the "could not be sent" notice are three canvases under it,
	/// shown by switching each canvas on, and whichever is on is read. Escape presses the form's
	/// own close button.
	/// </summary>
	public sealed class ReportScreen: ViewScreen<ReportController> {
		public override int Layer => Layers.Overlay;

		// The form exists in the settlement and on the world map, one per scene, held by nothing.
		protected override ReportController Locate() {
			int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex;
			return scene == Scenes.GameIndex || scene == Scenes.WorldMapIndex ? UnityEngine.Object.FindObjectOfType<ReportController>(true) : null;
		}

		protected override bool IsShown(ReportController view) => view.isActive;

		protected override void Build(GraphBuilder b, ReportController view) {
			var form = view.userReportPopup;
			new ViewReader(b)
				.Use(form.CategoryDropdown, ControlNodes.Dropdown(form.CategoryDropdown, () => Loc.T("common.report.category")))
				// Two picture buttons: one opens the developers' Discord, one copies their email
				// address (the only text inside it is the "copied" note it flashes).
				.On<Eremite.View.UI.LinkButton>(link => b.Button(link.button, () => Loc.T("common.report.discord")))
				.On<Eremite.View.HUD.CopyTextButton>(copy => b.Button(copy.button, () => Loc.T("common.report.copy_email")))
				.Read(view.content.transform);
		}
	}

	/// <summary>
	/// The credits, a scene of their own that scrolls by itself. Each heading and each credit is a
	/// line to arrow through. The game leaves the credits when its Cancel key (Escape unless the
	/// player changed it) is held for two seconds; it listens to the key itself, whatever the mod
	/// does. So the first line says so, and so does a tap of Escape.
	/// </summary>
	public sealed class CreditsScreen: ViewScreen<Eremite.Intro.CreditsController> {
		public override int Layer => Layers.Base;

		protected override Eremite.Intro.CreditsController Locate()
			=> UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex == Scenes.CreditsIndex
				? UnityEngine.Object.FindObjectOfType<Eremite.Intro.CreditsController>()
				: null;

		protected override bool IsShown(Eremite.Intro.CreditsController view) => view.gameObject.activeInHierarchy;
		protected override string Title(Eremite.Intro.CreditsController view) => Loc.T("common.credits.title");
		protected override void Close(Eremite.Intro.CreditsController view) => Tts.Speak(Leave(), interrupt: true);

		private static string Leave()
			=> Loc.T("common.credits.leave", new { key = Eremite.MB.InputService.GetBindingsName(Eremite.MB.InputConfig.Cancel) });

		protected override void Build(GraphBuilder b, Eremite.Intro.CreditsController view) {
			b.Line("credits:leave", Leave);
			new ViewReader(b)
				// A credit is a role and a name side by side: one line. There are hundreds, so its
				// texts are read when it is spoken, not on every render (as b.Line would).
				.On<Eremite.Intro.CreditsLine>(line => b.AddItem(ControlNodes.Id(line), UI.GraphNodes.Text(() => Spoken.Texts(line))))
				.Read(view.scroll.content);
		}
	}

	/// <summary>The roadmap: a list of planned features, each with a checkmark once it is in the
	/// game. The checkmark is a picture, so each feature is one line that says when it is done.</summary>
	public sealed class RoadmapScreen: PopupScreen<RoadmapPopup> {
		public RoadmapScreen() : base(title: p => PopupScreens.Header(p, "Title")) { }

		protected override void Build(GraphBuilder b, RoadmapPopup popup) {
			Reader(b, popup)
				.On<RoadmapSlot>(slot => b.Line("roadmap:" + slot.GetInstanceID(), () => slot.checkmark != null && slot.checkmark.activeSelf
					? Loc.T("common.roadmap.done", new { feature = slot.text.text })
					: slot.text.text))
				.Read(Content(popup));
		}
	}

	/// <summary>The "what's new" popup: one game update at a time, with two arrow buttons that page
	/// through older and newer updates. The arrows are pictures, so they are named here, and
	/// pressing one goes to the top of the update it turned to.</summary>
	public sealed class UpdatesScreen: PopupScreen<UpdatesPopup> {
		public UpdatesScreen() : base(title: p => PopupScreens.Header(p, "Title")) { }

		protected override void Build(GraphBuilder b, UpdatesPopup popup) {
			Reader(b, popup)
				.Use(popup.prevButton, Arrow(popup, popup.prevButton, "common.updates.previous"))
				.Use(popup.nextButton, Arrow(popup, popup.nextButton, "common.updates.next"))
				.Skip(popup.closeButton)
				.Read(Content(popup));
			b.Close(popup.closeButton);
		}

		private static NodeVtable Arrow(UpdatesPopup popup, UnityEngine.UI.Button button, string labelKey)
			=> ControlNodes.Button(button, () => Loc.T(labelKey))
				.ThenFocusId(() => GraphBuilderControls.TextId(popup.nameText));
	}
}
