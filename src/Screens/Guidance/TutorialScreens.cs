using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite.Tutorial.Views;

namespace ATSAccessibility.Screens.Guidance {
	/// <summary>
	/// The tutorial bubble while it waits for its button. The game holds the tutorial there until
	/// the button is pressed (its own Space and Enter press it, even while it has every other key
	/// locked), so the bubble has the keyboard: the text as a line, and the bubble's button, where
	/// focus lands. Enter presses the button. When no button is shown the bubble is only text that
	/// stays up while the player does what it asks; then this screen is not there, and
	/// <see cref="TutorialGuide"/> alone speaks the text.
	///
	/// The text is not this screen's to announce: it was spoken when it appeared, seconds before
	/// the game finished revealing it and showed the button. The screen has no name for the same
	/// reason, so what is heard is the text and then "Continue".
	/// </summary>
	public sealed class TutorialScreen: ViewScreen<TutorialTooltip> {
		public override string Key => "guidance.tutorial";

		// Over popups: the bubble is drawn over everything, and the tutorial waits for it.
		public override int Layer => Layers.Overlay;

		protected override TutorialTooltip Locate() => TutorialGuide.Tip;

		// The bubble is another object in each scene, and the game's own registry is a cheap
		// place to ask.
		protected override TutorialTooltip Resolve() => TutorialGuide.Tip;

		// Not at "Press any key to start": that bubble has a button too, but any key will do
		// (TutorialStartScreen).
		protected override bool IsShown(TutorialTooltip tip) => TutorialGuide.Waiting(tip) && !TutorialGuide.AwaitsAnyKey;

		protected override void Build(GraphBuilder b, TutorialTooltip tip) {
			b.Line("tutorial:text", () => TutorialGuide.Instruction(tip));
			b.Button(tip.button, () => {
				string label = ControlLabels.Of(tip.button);
				return string.IsNullOrWhiteSpace(label) ? Loc.T("guidance.tutorial.continue") : label;
			});
			b.SetStart(ControlNodes.Id(tip.button));
		}

		// The bubble has no way out but its button: Escape does nothing, as in the game.
		protected override void Close(TutorialTooltip tip) { }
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

	/// <summary>
	/// Never shown. The screen manager asks every registered screen once a frame whether it is
	/// showing, and an area has no other tick: this is where the tutorial bubble is watched for a
	/// new text.
	/// </summary>
	public sealed class TutorialWatch: Screen {
		public override string Key => "guidance.tutorial.watch";

		public override bool IsActive() {
			TutorialGuide.Poll();
			return false;
		}
	}
}
