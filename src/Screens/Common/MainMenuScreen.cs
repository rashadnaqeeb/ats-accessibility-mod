using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite.Controller;
using Eremite.MenuGenerator;
using Eremite.View.GameNews;
using Eremite.View.HUD;
using Eremite.View.Menu;
using Eremite.View.UI.Platforms;
using Eremite.Voting;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ATSAccessibility.Screens.Common {
	/// <summary>
	/// The game's main menu. The game has no single view class for it: the menu canvas holds
	/// independent button components (LoadGameButton, NewGameButton, OptionsButton,
	/// QuitAppButton, CreditsMenuButton, RoadmapButton, LinkButton, ProfilesPanel, DlcShopButton,
	/// VotingPanel, MenuNewsPanel), each wiring its own Unity Button. So the screen lists the
	/// canvas's shown buttons, in the order the canvas holds them, and presses them.
	///
	/// Tab stops: the main buttons (Play, Options, Quit); everything else on the canvas (credits,
	/// links, the profile button with the current profile's name, the vote button with its time
	/// left, the DLC buttons, which are icons named by their tooltips); the news, when the game
	/// shows any; the version line.
	///
	/// The popups these buttons open have screens of their own and cover this one.
	/// </summary>
	public sealed class MainMenuScreen: Screen {
		// The canvas is found through the Play button, the one component every menu build has.
		// Only the reference is kept, and Unity's null check drops it when the scene unloads.
		private LoadGameButton _anchor;

		public override string Key => "common.mainmenu";
		public override int Layer => Layers.Base;

		private float _searchAt;

		public override bool IsActive() {
			if (SceneManager.GetActiveScene().buildIndex != Scenes.MenuIndex) { _anchor = null; return false; }
			// Searched for at most twice a second while the menu is still loading.
			if (_anchor == null && UnityEngine.Time.unscaledTime >= _searchAt) {
				_searchAt = UnityEngine.Time.unscaledTime + 0.5f;
				_anchor = Object.FindObjectOfType<LoadGameButton>();
			}
			return _anchor != null && _anchor.gameObject.activeInHierarchy;
		}

		// The scene drawn behind the menu.
		public override IEnumerable<object> LookThings { get { yield return Object.FindObjectOfType<MenuMapGenerator>(); } }

		public override void Build(GraphBuilder b) {
			if (_anchor == null) return;
			Transform main = _anchor.transform.parent;
			Transform canvas = _anchor.GetComponentInParent<Canvas>().rootCanvas.transform;
			var news = canvas.GetComponentInChildren<MenuNewsPanel>(false);

			b.BeginStop("main").PushContext(Loc.T("common.mainmenu.title"), Loc.T("common.role.list"));
			foreach (var button in main.GetComponentsInChildren<Button>(false)) b.Button(button);
			b.PopContext();

			b.BeginStop("more");
			foreach (var button in canvas.GetComponentsInChildren<Button>(false)) {
				if (button.transform.IsChildOf(main)) continue;
				if (news != null && button.transform.IsChildOf(news.transform)) continue;
				if (string.IsNullOrWhiteSpace(ControlLabels.Of(button))) continue; // an unnamed decoration button

				// The profile button says which profile is active beside it, the vote button how
				// long the vote stays open. A DLC button shows by its color whether the DLC is active;
				// its tooltip says so in words.
				var profiles = button.GetComponentInParent<ProfilesPanel>();
				var voting = button.GetComponentInParent<VotingPanel>();
				var dlc = button.GetComponentInParent<DlcShopButton>();
				var node = b.Button(button);
				if (profiles != null) node.WithValue(() => profiles.profileText.text);
				else if (voting != null) node.WithValue(() => voting.timeText.text);
				else if (dlc != null) node.WithValue(() => dlc.GetTooltipDesc());
			}

			if (news != null) {
				b.BeginStop("news").PushContext(Loc.T("common.mainmenu.news"), Loc.T("common.role.list"));
				foreach (var slot in news.slots) {
					if (slot == null || !slot.gameObject.activeInHierarchy) continue;
					b.Text(slot.header);
					b.Text(slot.content);
					b.Button(slot.linkButton, () => slot.linkText.text);
				}
				b.Button(news.updatesButton);
				b.PopContext();
			}

			var version = canvas.GetComponentInChildren<VersionText>(false);
			if (version != null) {
				b.BeginStop("version");
				b.Line("mainmenu:version", () => Loc.T("common.mainmenu.version", new { version = version.text.text }));
			}
		}
	}
}
