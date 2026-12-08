using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite.Tutorial.Views;

namespace ATSAccessibility.Screens.Guidance {
	/// <summary>
	/// The tutorial bubble while its page waits for its button. The game holds the tutorial there
	/// until the button is pressed (its own Space and Enter press it, even while it has every
	/// other key locked), so the bubble has the keyboard: the text as a line, and the bubble's
	/// button, where focus lands. A page that asks for something done elsewhere has no button;
	/// then this screen is not there, and <see cref="TutorialGuide"/> alone speaks the text.
	///
	/// The game reveals a page letter by letter and shows the button only at the end, seconds
	/// after the page was spoken. The screen is up for all of that time, so that an early Enter
	/// does not land on the map; the button's line reads "Wait" until the button is there and then
	/// says "Continue", which is the cue that the tutorial can go on. Enter on the text presses the
	/// button too, as on any screen with one thing to press.
	///
	/// The screen also stays up over the second or two between one such text and the next, so
	/// the keyboard does not go back to the map, and the map does not announce itself, between
	/// every two texts of a row.
	///
	/// The text is not this screen's to announce (it was spoken when it appeared), and the screen
	/// has no name for the same reason: what is heard is the text and then "Continue".
	///
	/// Escape steps away from the bubble and leaves it waiting, to look at what it describes;
	/// the repeat key reads it again and brings this screen back.
	/// </summary>
	public sealed class TutorialScreen: ViewScreen<TutorialTooltip> {
		private static readonly ControlId ContinueId = ControlId.Structural("guidance:tutorial:continue");

		public override string Key => "guidance.tutorial";

		// Over the map and every panel on it (the embark screen, a building's panel), and under
		// popups: a popup the game opens beside the bubble must be answered first. At the start
		// of the world tour the game waits for the level-up popup to close before it listens to
		// the bubble at all.
		public override int Layer => Layers.Popup - 1;

		protected override TutorialTooltip Locate() => TutorialGuide.Tip;

		// The bubble is another object in each scene, and the game's own registry is a cheap
		// place to ask.
		protected override TutorialTooltip Resolve() => TutorialGuide.Tip;

		// Not while "Press any key to start" is up: that bubble has a button too, but any key will
		// do (TutorialStartScreen). Once it is answered, the gap to the first text is covered.
		protected override bool IsShown(TutorialTooltip tip)
			=> !(TutorialGuide.AwaitsAnyKey && TutorialGuide.Shown(tip)) && (TutorialGuide.Waiting(tip) || TutorialGuide.Upcoming(tip));

		protected override void Build(GraphBuilder b, TutorialTooltip tip) {
			// No text line in the gap before the next text shows.
			b.Line("tutorial:text", () => TutorialGuide.Shown(tip) ? TutorialGuide.Instruction(tip) : null);
			// Always declared, so focus has a place to wait. Its name is spoken when it can be pressed;
			// "Wait" is only read on arriving, not each time a text is answered.
			b.AddItem(ContinueId, GraphNodes.Button(() => Pressable(tip) ? ButtonName(tip) : null, () => Continue(tip)).WithLiveName()
				.With(new NodeAnnouncement(() => Pressable(tip) ? Loc.T("common.role.button") : null, kind: AnnouncementKinds.Role))
				.With(new NodeAnnouncement(() => Pressable(tip) ? null : Loc.T("guidance.tutorial.not_yet"))));
			b.SetStart(ContinueId);
		}

		private static string ButtonName(TutorialTooltip tip) {
			string label = ControlLabels.Of(tip.button);
			return string.IsNullOrWhiteSpace(label) ? Loc.T("guidance.tutorial.continue") : label;
		}

		private static bool Pressable(TutorialTooltip tip) => TutorialGuide.Shown(tip) && TutorialGuide.Ready(tip);

		private static void Continue(TutorialTooltip tip) {
			if (!Pressable(tip)) {
				Tts.Speak(Loc.T("guidance.tutorial.wait"), interrupt: true);
				return;
			}
			// A click, as for every control. Should the click not get through (the bubble fades in
			// under a group that takes no clicks yet), the button is told what the game's own
			// Space and Enter tell it: TutorialTooltip.UpdateInput invokes its onClick.
			if (!Press.Left(tip.button)) tip.button.onClick.Invoke();
		}

		protected override void Close(TutorialTooltip tip) => TutorialGuide.Leave(tip);
	}

	/// <summary>
	/// The start of the second, third and fourth tutorial: the game shows "Press any key to
	/// start" and waits for any key at all, read through its own input service. While that is up
	/// the keyboard is the game's: the mod's keys stand down and the game's are not blocked, so
	/// whatever the player presses starts the tutorial. The text itself is spoken by
	/// <see cref="TutorialGuide"/>.
	/// </summary>
	public sealed class TutorialStartScreen: Screen {
		public override string Key => "guidance.tutorial.start";
		public override int Layer => Layers.Overlay;
		public override bool Exclusive => true;
		public override bool CapturesRawInput => true;

		public override bool IsActive() => TutorialGuide.AwaitsAnyKey && TutorialGuide.Shown(TutorialGuide.Tip);
	}
}
