using ATSAccessibility.Input;
using ATSAccessibility.Map;
using ATSAccessibility.Map.Tools;
using ATSAccessibility.UI.Controls;
using Eremite;
using Eremite.Controller;
using Eremite.Tutorial.Model;
using Eremite.Tutorial.Views;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ATSAccessibility.Screens.Guidance {
	/// <summary>
	/// The game's tutorial, spoken. The game teaches with one bubble of text, the
	/// <see cref="TutorialTooltip"/>, in the tutorial settlements and on the world map alike: a
	/// controller moves the tutorial from phase to phase, each phase shows its text in the bubble,
	/// and the tutorial goes on when the player presses the bubble's button or does what the text
	/// asks.
	///
	/// - Each text is spoken when it appears, after whatever is being said (the game started it): a
	///   text with a button by the bubble's screen, whose focus lands on it, any other from here.
	///   Every text also goes into the event history.
	/// - A text that explains the mouse, a place on screen or a key the mod replaces ("select the
	///   crown icon below") is never spoken: the mod's own text takes its place, with what it
	///   teaches and the mod's way to do it.
	/// - A text that names a goal and not the way is the game's own, followed where the way is not
	///   plain by a sentence of the mod's.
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
		// The bubble object the page was spoken from: the bubble leaves the game's registry while
		// its canvas is off (inside the Smoldering City) and comes back as the same object, while
		// a new scene brings another one, whose first page is new even when its words are not.
		private static TutorialTooltip _spokenBy;
		// When the player last answered a bubble (unscaled seconds): its button was pressed, or the
		// bubble closed after showing it.
		private static float _answeredAt = float.MinValue;
		// The step whose bubble was answered: some steps make the game wait a while before the next.
		private static TutorialPhase _answeredStep;
		// The tutorial's phase as last seen, and when it changed and when a popup was last up
		// (unscaled seconds).
		private static TutorialPhase _phase;
		private static float _phaseAt = float.MinValue, _popupAt = float.MinValue;
		// The scene's step definitions, found once per scene: references to the game's own objects.
		private static TutorialText[] _steps;
		private static int _stepsScene = -1;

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
		public static bool Ready(TutorialTooltip tip) {
			if (!ButtonUp(tip)) return false;
			// The world tour's first text is the one place where the game is not yet listening
			// when the button shows: it first waits for the level-up popup to be closed, then for
			// a set delay (WorldTutorialController.ShowWorldIntroTutorial), and a press before that
			// is lost and leaves the tour stuck with the game's input locked. The button counts as
			// there only once the game listens.
			if (tip.trigger != null && tip.trigger.showOn == TutorialPhase.WorldIntro) {
				if (PopupScreens.Shown.Count > 0) return false;
				if (Time.unscaledTime - _popupAt < MB.Settings.tutorialsConfig.worldIntroMovementDelay + ListenMargin) return false;
			}
			return true;
		}

		private const float ListenMargin = 0.5f;

		private static bool ButtonUp(TutorialTooltip tip) => tip.button.gameObject.activeInHierarchy;

		/// <summary>Whether the bubble's page waits, or will wait, for its button: from the moment
		/// the page appears (the button itself comes seconds later) until the button is pressed.
		/// A page that asks for something done elsewhere has no button and never waits.</summary>
		public static bool Waiting(TutorialTooltip tip) {
			if (!Shown(tip) || Text(tip) == _left) return false;
			if (ButtonUp(tip)) return true;
			return tip.trigger != null && tip.trigger.buttonEnabled && Text(tip) == _spoken && !_answered;
		}

		/// <summary>Whether the next text is on its way: the tutorial has moved, or is about to move,
		/// to a phase whose text has not shown yet (each waits a second or more first). The
		/// bubble's screen stays up over that gap, so that the keyboard does not go back to the map
		/// and announce it between one text and the next. A text the player answers elsewhere (no
		/// button: "choose a tile") is waited for too when it follows a text just answered, so the
		/// map is named after that instruction, not before it. Never longer than the game's own
		/// pause, the text's delay and a margin.</summary>
		public static bool Upcoming(TutorialTooltip tip) {
			float now = Time.unscaledTime;
			float grace = AnswerGrace + PauseAfter(_answeredStep);
			// The press is answered: the game moves on a frame or more later, when its tutorial
			// controller notices, so the gap is covered until then.
			if (now - _answeredAt < grace) return true;
			var next = StepFor(_phase);
			if (next == null) return false;
			if (tip != null && tip.isShown && ReferenceEquals(tip.trigger, next)) return false; // it is here
			if (now - _phaseAt >= next.showDelay + ArrivalMargin) return false;
			if (next.buttonEnabled) return true;
			return _phaseAt >= _answeredAt && _phaseAt - _answeredAt < grace + AnswerGrace;
		}

		// The bubble's own fade and start-up after its delay.
		private const float ArrivalMargin = 2f;

		// How long after an answer the game may take to move to its next phase.
		private const float AnswerGrace = 1f;

		// What the game does between an answered step and the next one, where it does more than
		// notice the answer (GameTutorialController): a set pause after "Press any key" in the
		// second tutorial, the camera flying back after the farm and the blightrot texts, and on
		// the world map the camera moving to the embark view after the seals text.
		private static float PauseAfter(TutorialPhase step) {
			var config = MB.Settings != null ? MB.Settings.tutorialsConfig : null;
			if (config == null) return 0f;
			switch (step) {
				case TutorialPhase.Tut2Input: return config.resolvePreDelay;
				case TutorialPhase.Farm:
				case TutorialPhase.BlightrotGrowth: return config.farmMovementDuration;
				case TutorialPhase.SealsGoal: return config.worldEmbarkMovementDuration;
				default: return 0f;
			}
		}

		// The text the game shows on a phase: the trigger of a TutorialText in the scene.
		private static TutorialTextTrigger StepFor(TutorialPhase phase) {
			int scene = SceneManager.GetActiveScene().handle;
			if (_steps == null || _stepsScene != scene) {
				_steps = Object.FindObjectsOfType<TutorialText>();
				_stepsScene = scene;
			}
			foreach (var step in _steps) {
				if (step == null || !step.isActiveAndEnabled || step.triggers == null) continue;
				foreach (var trigger in step.triggers)
					if (trigger != null && trigger.showOn == phase) return trigger;
			}
			return null;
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

		/// <summary>What the player hears for the bubble's page: the game's text, with the mod's
		/// sentence after it where there is one, or the mod's text in its place.</summary>
		public static string Instruction(TutorialTooltip tip) {
			// The phase the shown text belongs to: the tutorial's own phase runs ahead of the bubble
			// by the few seconds the next text waits before it shows.
			var phase = tip.trigger != null ? tip.trigger.showOn : TutorialPhase.None;
			string own = Replacement(phase);
			if (own != null) return own;
			string text = Text(tip), hint = Hint(phase);
			return hint == null ? text : Loc.T("guidance.tutorial.with_hint", new { text, hint });
		}

		// The first tutorial's texts are the mod author's: they introduce a new player to the mod as
		// the tutorial goes. The other phases here are those whose text of the game's explains the
		// mouse, points at the screen or names the game's own keys. Each is one page.
		private static string Replacement(TutorialPhase phase) {
			string next = OperatingTexts.Next, press = OperatingTexts.Press;
			switch (phase) {
				case TutorialPhase.CameraControl:
					return Loc.T("guidance.tutorial.text.camera", new {
						menu = InputManager.KeyOf("mod.menu"), help = Loc.T("mod.help.menu"), tutorial = Loc.T("mod.docs.tutorial"), keylist = InputManager.KeyOf("help.keys"),
					});
				case TutorialPhase.Impatience: return Loc.T("guidance.tutorial.text.impatience");
				case TutorialPhase.Reputation:
					return Loc.T("guidance.tutorial.text.reputation", new {
						next, stop = Loc.T("settlement.status.name"), map = InputManager.KeyOf("settlement.readout.summary"),
						anywhere = InputManager.KeyOf("settlement.readout.summaryAnywhere"),
					});
				case TutorialPhase.ReputationPick: return Loc.T("guidance.tutorial.text.blueprint", new { next, stop = OperatingTexts.Waiting });
				case TutorialPhase.TimeControl:
					return Loc.T("guidance.tutorial.text.time", new {
						anywhere = InputManager.KeyOf(SettlementMap.Actions.PauseAnywhere), map = InputManager.KeyOf(SettlementMap.Actions.Pause),
					});
				case TutorialPhase.Wood:
					return Loc.T("guidance.tutorial.text.wood", new {
						next, press, stop = Loc.T("settlement.build.name"), place = InputManager.KeyOf(ModeKeys.Finish), orders = InputManager.KeyOf("settlement.go.orders"),
					});
				case TutorialPhase.InstallingEngines: return Loc.T("guidance.tutorial.text.engines", new { next, press, stop = Loc.T("buildings.section.rainpunk") });
				case TutorialPhase.CyclePreFinish: return Loc.T("guidance.tutorial.text.cycle", new { end = InputManager.KeyOf("worldmap.cycle.end") });
				default: return null;
			}
		}

		// What the mod adds to a phase whose text names a goal and not the way to it. The other
		// phases explain and ask for nothing but the button.
		private static string Hint(TutorialPhase phase) {
			switch (phase) {
				case TutorialPhase.CapitalUpgrade:
					return Loc.T("guidance.tutorial.hint.capital", new {
						home = InputManager.KeyOf(HexMap.Actions.Home), press = InputManager.KeyOf(HexMap.Actions.Activate),
					});
				case TutorialPhase.EmbarkIntro:
					string Key(string action) => InputManager.KeyOf(action);
					string n = Key(HexMap.Actions.North), ne = Key(HexMap.Actions.NorthEast), se = Key(HexMap.Actions.SouthEast),
						s = Key(HexMap.Actions.South), sw = Key(HexMap.Actions.SouthWest), nw = Key(HexMap.Actions.NorthWest);
					// The six keys stand around S, unless the player has moved them.
					string center = nw + n + ne + sw + s + se == "QWEZXC" ? Loc.T("guidance.tutorial.hint.embark.center", new { center = "S" }) + " " : "";
					return Loc.T("guidance.tutorial.hint.embark.hexes") + " " + center + Loc.T("guidance.tutorial.hint.embark.keys", new {
						n, ne, se, s, sw, nw, press = Key(HexMap.Actions.Activate), status = Key("worldmap.readout.embark"),
					});
				default: return null;
			}
		}

		/// <summary>A number that goes up with each text the game shows.</summary>
		public static int Page { get; private set; }

		// The text shown last, for the repeat key once the game has taken its bubble away.
		private static string _last;

		/// <summary>Once a frame: speak a text the bubble did not show a moment ago.</summary>
		public static void Poll() {
			// Nothing is read under the loading screen, as for every screen: the tutorial holds it
			// up itself until its first step.
			if (GameState.Loading) return;
			float now = Time.unscaledTime;
			var phase = Phase;
			if (phase != _phase) {
				_phase = phase;
				_phaseAt = now;
			}
			if (PopupScreens.Shown.Count > 0) _popupAt = now;

			var tip = Tip;
			// Out of the registry for a moment (its canvas is off): nothing has changed yet.
			if (tip == null) return;
			if (!tip.isShown) {
				if (_spoken != null && _buttonSeen && !_answered) {
					_answered = true;
					_answeredAt = now;
					_answeredStep = tip.trigger != null ? tip.trigger.showOn : TutorialPhase.None;
				}
				_spoken = null;
				_left = null;
				return;
			}
			// Up, but its part of the screen is switched off (the player is inside the Smoldering
			// City): it has been read, and is not read again on the way back.
			if (!Shown(tip)) return;
			string text = Text(tip);
			if (text == _spoken && ReferenceEquals(tip, _spokenBy)) {
				if (ButtonUp(tip)) _buttonSeen = true;
				else if (_buttonSeen && !_answered) {
					_answered = true;
					_answeredAt = now;
					_answeredStep = tip.trigger != null ? tip.trigger.showOn : TutorialPhase.None;
				}
				return;
			}
			_spoken = text;
			_spokenBy = tip;
			_buttonSeen = false;
			_answered = false;
			_left = null;
			Page++;
			_last = Instruction(tip);
			Events.GameEvents.History?.Append(TextUtil.StripRichText(_last), null);
			if (AwaitsAnyKey || !Waiting(tip)) Tts.Speak(_last); // the game started it: it waits its turn
		}

		/// <summary>The repeat key: the current instruction again, at once, or the last one when the
		/// game has closed its bubble.</summary>
		public static void Repeat() {
			var tip = Tip;
			if (_left != null && Shown(tip)) {
				// A bubble the player stepped away from has the keyboard again, and its screen reads it.
				_left = null;
				Tts.Stop();
				return;
			}
			_left = null;
			Tts.Speak(Shown(tip) ? Instruction(tip) : _last ?? Loc.T("guidance.tutorial.none"), interrupt: true);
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

		/// <summary>At module load, which can run again on this same assembly (a rolled back
		/// reload): start with nothing spoken and no game objects held.</summary>
		public static void Register() {
			_spoken = _left = _last = null;
			_spokenBy = null;
			_buttonSeen = _answered = false;
			_answeredAt = _phaseAt = _popupAt = float.MinValue;
			_answeredStep = _phase = TutorialPhase.None;
			_steps = null;
			_stepsScene = -1;
			SettlementMap.Cursor.Moved += OnCursorMoved;
		}
	}
}
