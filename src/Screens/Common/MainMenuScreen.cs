using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite;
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
	/// independent button components (LoadGameButton, OptionsButton, QuitAppButton,
	/// CreditsMenuButton, RoadmapButton, LinkButton, ProfilesPanel, DlcShopButton, VotingPanel),
	/// each wiring its own Unity Button. So the screen lists the canvas's shown buttons, in the
	/// order the canvas holds them, and presses them.
	///
	/// Three Tab stops: the main buttons (Play, Options, Quit); everything else on the canvas
	/// (credits, links, the profile button with the current profile's name, the DLC buttons named
	/// by their tooltips); the version line.
	///
	/// The screen steps aside while any game popup is open over the menu.
	/// </summary>
	public sealed class MainMenuScreen: Screen {
		private const string MenuScene = "Menu";

		// The canvas is found through the Play button, the one component every menu build has.
		// Only the reference is kept, and Unity's null check drops it when the scene unloads.
		private LoadGameButton _anchor;

		public override string Key => "common.mainmenu";
		public override int Layer => 0;
		// A popup over the menu pops this screen; closing it should return to the button that opened it.
		public override bool KeepStateOnPop => true;

		public override bool IsActive() {
			if (SceneManager.GetActiveScene().name != MenuScene) { _anchor = null; return false; }
			if (_anchor == null) _anchor = Object.FindObjectOfType<LoadGameButton>();
			if (_anchor == null || !_anchor.gameObject.activeInHierarchy) return false;
			return !MB.PopupsService.AnyPopupActive();
		}

		public override void Build(GraphBuilder b) {
			if (_anchor == null) return;
			Transform main = _anchor.transform.parent;
			Transform canvas = _anchor.GetComponentInParent<Canvas>().rootCanvas.transform;

			b.BeginStop("main").PushContext(Loc.T("common.mainmenu.title"), Loc.T("common.role.list"));
			foreach (var button in main.GetComponentsInChildren<Button>(false))
				b.AddItem(ControlId.Referenced(button, "mainmenu:main:" + button.GetInstanceID()), ControlNodes.Button(button));
			b.PopContext();

			b.BeginStop("more");
			foreach (var button in canvas.GetComponentsInChildren<Button>(false)) {
				if (button.transform.IsChildOf(main)) continue;
				var id = ControlId.Referenced(button, "mainmenu:more:" + button.GetInstanceID());

				// The profile button says which profile is active beside it.
				var profiles = button.GetComponentInParent<ProfilesPanel>();
				if (profiles != null) {
					b.AddItem(id, ControlNodes.Button(button, null, () => profiles.profileText.text, null));
					continue;
				}

				// A DLC button is an icon: its name and description are its tooltip's.
				var dlc = button.GetComponent<DlcShopButton>();
				if (dlc != null) {
					SimpleTooltipRemoteTrigger tip = dlc.trigger;
					b.AddItem(id, ControlNodes.Button(button, () => tip.headerSource?.Invoke(), () => tip.descSource?.Invoke()));
					continue;
				}

				if (ControlNodes.LabelOf(button) == null) continue; // an unlabeled decoration button
				b.AddItem(id, ControlNodes.Button(button));
			}

			var version = canvas.GetComponentInChildren<VersionText>(false);
			if (version != null) {
				b.BeginStop("version");
				b.AddItem(ControlId.Structural("mainmenu:version"),
					GraphNodes.Text(() => Loc.T("common.mainmenu.version", new { version = version.text.text })));
			}
		}
	}
}
