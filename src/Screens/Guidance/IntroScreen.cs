using System;
using System.Collections.Generic;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite.Controller;
using Eremite.Intro;
using Eremite.View;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ATSAccessibility.Screens.Guidance {
	/// <summary>
	/// The intro cutscene, played once for a new profile before the first tutorial. It is a
	/// timeline about half a minute long with three sentences of text and no controls. The screen
	/// says that the intro is playing and how to skip it, and speaks each sentence when the
	/// timeline shows it, except in English: the game's narrator speaks English.
	///
	/// Skipping is the game's own: hold its Cancel key (Escape unless changed) for two seconds (its SkipCutscenePanel). The
	/// keyboard is left to the game for the whole scene, so that hold arrives.
	/// </summary>
	public sealed class IntroScreen: ViewScreen<IntroController> {
		// The sentences of the scene (the texts whose string keys start with "Intro_"), in order,
		// and which of them were spoken. References to the scene's own objects, found once.
		private LocalizationText[] _lines;
		private bool[] _said;

		public override string Key => "guidance.intro";
		public override bool CapturesRawInput => true;

		protected override string Title(IntroController intro) => Loc.T("guidance.intro.title", new { key = Eremite.MB.InputService.GetBindingsName(Eremite.MB.InputConfig.Cancel) });

		// Nothing holds the controller, so the scene is searched, and only the intro scene.
		protected override IntroController Locate()
			=> SceneManager.GetActiveScene().buildIndex == Scenes.IntroIndex ? UnityEngine.Object.FindObjectOfType<IntroController>() : null;

		protected override bool IsShown(IntroController intro) => !intro.isFinished;

		protected override void Build(GraphBuilder b, IntroController intro) { }

		// No way out but the game's own skip.
		protected override void Close(IntroController intro) { }

		// The controller the sentences were found for: a screen that leaves the stack and comes
		// back during the same intro does not say again what it has said.
		private IntroController _for;

		public override void OnPush() {
			base.OnPush();
			if (_lines != null && _for != null && ReferenceEquals(_for, View)) return;
			_for = View;
			var found = new List<LocalizationText>();
			foreach (var text in UnityEngine.Object.FindObjectsOfType<LocalizationText>(true))
				if (text.Key != null && text.Key.StartsWith("Intro_", StringComparison.Ordinal)) found.Add(text);
			found.Sort((x, y) => string.CompareOrdinal(x.Key, y.Key));
			_lines = found.ToArray();
			_said = new bool[_lines.Length];
			if (_lines.Length == 0) Main.Log?.Error("[intro] no text with an Intro_ key in the scene: the intro's sentences are not read");
		}

		public override void OnUpdate() {
			if (_lines == null || Localization.LocalizationManager.Language == "en") return;
			for (int i = 0; i < _lines.Length; i++) {
				if (_said[i] || !Visible(_lines[i])) continue;
				_said[i] = true;
				Tts.Speak(_lines[i].text.text); // the game shows it: it waits its turn
			}
		}

		// The timeline brings each sentence in; whichever way it does that (switching the object
		// on, fading a group, fading the text), a sentence counts once it is mostly there.
		private static bool Visible(LocalizationText line) {
			if (line == null || line.text == null || !GraphBuilderControls.Shown(line.text)) return false;
			if (string.IsNullOrWhiteSpace(line.text.text)) return false;
			return line.text.alpha > 0.5f && line.text.canvasRenderer.GetAlpha() > 0.5f;
		}
	}
}
