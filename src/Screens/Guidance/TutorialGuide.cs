using ATSAccessibility.Map;
using ATSAccessibility.UI.Controls;
using Eremite.Controller;
using Eremite.Tutorial.Model;
using Eremite.Tutorial.Views;
using UnityEngine;

namespace ATSAccessibility.Screens.Guidance {
	/// <summary>
	/// The game's tutorial, spoken. The game teaches with one bubble of text, the
	/// <see cref="TutorialTooltip"/>, in the tutorial settlements and on the world map alike: a
	/// controller moves the tutorial from phase to phase, each phase shows its text in the bubble,
	/// and the tutorial goes on when the player presses the bubble's button or does what the text
	/// asks.
	///
	/// - Each text is spoken when it appears, after whatever is being said (the game started it).
	/// - A text that points at something on screen ("select the crown icon below") is followed by
	///   one sentence of the mod's saying where that is for a keyboard player.
	/// - A key repeats the current instruction.
	///
	/// Nothing of the game's is kept but the last text spoken, to know a new one.
	/// </summary>
	internal static class TutorialGuide {
		// The page last spoken, to know a new one.
		private static string _spoken;
		// Whether that page's button was seen and has gone again: the player pressed it.
		private static bool _buttonSeen, _answered;
		// The page the player stepped away from with Escape, leaving the bubble waiting.
		private static string _left;

		/// <summary>The game's tutorial bubble in the loaded scene, or null. The game keeps it in
		/// its tooltips service and finds it there itself.</summary>
		public static TutorialTooltip Tip {
			get {
				var controller = MainController.Instance;
				var services = controller != null ? controller.AppServices : null;
				var tooltips = services != null ? services.TooltipsService : null;
				var tip = tooltips != null ? tooltips.Get<TutorialTooltip>() : null;
				return tip != null ? tip : null; // a destroyed bubble reads as none
			}
		}

		/// <summary>Whether the bubble is up with a text in it.</summary>
		public static bool Shown(TutorialTooltip tip)
			=> tip != null && tip.isShown && tip.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(Text(tip));

		/// <summary>The page the bubble shows. The game writes the whole page at once and only
		/// reveals it letter by letter, so it can be read from the first frame.</summary>
		public static string Text(TutorialTooltip tip) => tip.textTyper.textMesh.text;

		/// <summary>Whether the bubble's button is there to press. The game shows it only once it
		/// has revealed the whole page, a letter at a time.</summary>
		public static bool Ready(TutorialTooltip tip) => tip.button.gameObject.activeInHierarchy;

		/// <summary>Whether the bubble's page waits, or will wait, for its button: from the moment
		/// the page appears (the button itself comes seconds later) until the button is pressed.
		/// A page that asks for something done elsewhere has no button and never waits.</summary>
		public static bool Waiting(TutorialTooltip tip) {
			if (!Shown(tip) || Text(tip) == _left) return false;
			if (Ready(tip)) return true;
			return tip.trigger != null && tip.trigger.buttonEnabled && Text(tip) == _spoken && !_answered;
		}

		/// <summary>Escape on the waiting bubble: the player steps away from it (to look at what it
		/// describes) and it stays up. The repeat key brings it back.</summary>
		public static void Leave(TutorialTooltip tip) => _left = Text(tip);

		/// <summary>The tutorial's phase, read from the game's tutorial service.</summary>
		public static TutorialPhase Phase {
			get {
				var meta = MetaController.Instance;
				var services = meta != null ? meta.MetaServices : null;
				var tutorial = services != null ? services.TutorialService : null;
				return tutorial != null ? tutorial.Phase.Value : TutorialPhase.None;
			}
		}

		/// <summary>True in the phases that only wait for any key ("Press any key to start").</summary>
		public static bool AwaitsAnyKey {
			get {
				var phase = Phase;
				return phase == TutorialPhase.Tut2Input || phase == TutorialPhase.Tut3Input || phase == TutorialPhase.Tut4Input;
			}
		}

		/// <summary>The bubble's page and, where the page points at something, the mod's sentence
		/// about where that is.</summary>
		public static string Instruction(TutorialTooltip tip) {
			string text = Text(tip);
			// The phase the shown text belongs to: the tutorial's own phase runs ahead of the bubble
			// by the few seconds the next text waits before it shows.
			string hint = tip.trigger != null ? Hint(tip.trigger.showOn) : null;
			return hint == null ? text : Loc.T("guidance.tutorial.with_hint", new { text, hint });
		}

		// What the mod adds to a phase whose text asks for something done with the mouse or names a
		// place on screen. The other phases explain and ask for nothing but the button, or name a
		// key that is the mod's key too ("Press Space to resume").
		private static string Hint(TutorialPhase phase) {
			switch (phase) {
				case TutorialPhase.CameraControl: return Loc.T("guidance.tutorial.hint.camera");
				case TutorialPhase.ReputationPick: return Loc.T("guidance.tutorial.hint.blueprint");
				case TutorialPhase.Wood: return Loc.T("guidance.tutorial.hint.build");
				case TutorialPhase.InstallingEngines: return Loc.T("guidance.tutorial.hint.engines");
				case TutorialPhase.CapitalUpgrade: return Loc.T("guidance.tutorial.hint.capital");
				case TutorialPhase.CyclePreFinish: return Loc.T("guidance.tutorial.hint.cycle");
				case TutorialPhase.EmbarkIntro: return Loc.T("guidance.tutorial.hint.embark");
				default: return null;
			}
		}

		/// <summary>Once a frame: speak a text the bubble did not show a moment ago.</summary>
		public static void Poll() {
			// Nothing is read under the loading screen, as for every screen: the tutorial holds it
			// up itself until its first step.
			if (GameState.Loading) return;
			var tip = Tip;
			if (!Shown(tip)) {
				_spoken = null;
				_left = null;
				return;
			}
			string text = Text(tip);
			if (text == _spoken) {
				if (Ready(tip)) _buttonSeen = true;
				else if (_buttonSeen) _answered = true;
				return;
			}
			_spoken = text;
			_buttonSeen = false;
			_answered = false;
			_left = null;
			Tts.Speak(Instruction(tip)); // the game started it: it waits its turn
		}

		/// <summary>The repeat key: the current instruction again, at once.</summary>
		public static void Repeat() {
			var tip = Tip;
			_left = null; // a bubble the player stepped away from has the keyboard again
			Tts.Speak(Shown(tip) ? Instruction(tip) : Loc.T("guidance.tutorial.none"), interrupt: true);
		}

		/// <summary>The first tutorial's first step asks the player to move the camera and waits
		/// until the game's camera reports a speed of its own (GameTutorialController.CameraHasMoved
		/// reads <c>movementVelocity</c>). A keyboard player moves the map cursor, and the mod
		/// brings the camera along without that speed ever being set, so the tutorial would wait
		/// for ever. A cursor move in that step is this player's camera move: it is reported the
		/// only way the game reads it, as a brief speed on the game's camera. There is no control
		/// to press for this.</summary>
		public static void OnCursorMoved(Vector2Int position) {
			if (Phase != TutorialPhase.CameraControl) return;
			var game = GameController.Instance;
			var camera = game != null ? game.CameraController : null;
			if (camera == null || camera.movementVelocity.magnitude >= CameraNudge) return;
			camera.movementVelocity = Vector3.right * CameraNudge;
		}

		// Well over the 0.1 the tutorial looks for, and small enough that the camera drifts a
		// fraction of a tile before the cursor's hold brings it back.
		private const float CameraNudge = 1f;

		public static void Register() {
			SettlementMap.Cursor.Moved += OnCursorMoved;
		}
	}
}
