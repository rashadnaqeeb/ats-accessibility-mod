using System.Linq;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite.Controller;
using Eremite.Intro;
using Eremite.Narration.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// The player's home in the citadel (the game's HomePopup): a conversation. The first line is
	/// what is being said; Enter on it goes on, where there is more. When the game asks for an
	/// answer, the answers follow it and focus lands on the first. The conversation is left by an
	/// answer, as in the game, which refuses Escape here.
	/// </summary>
	public sealed class HomeScreen: PopupScreen<HomePopup> {
		public HomeScreen() : base(titleKey: "meta.home.title") { }

		protected override void Build(GraphBuilder b, HomePopup popup) {
			var npc = popup.npcPanel;
			var speech = ControlNodes.Id(npc.button);
			b.BeginStop("speech");
			b.PushContext(Spoken.Join(Shown(npc.npcName), Shown(npc.npcLabel)));
			// Only a speech that goes on is a button; with the answers up it is a plain line, so it
			// does not say "disabled".
			if (npc.button.interactable)
				b.AddItem(speech, ControlNodes.Button(npc.button, () => Speech(npc)).WithLiveName()
					.Pressing(npc.button, () => {
						if (GraphBuilderControls.Shown(npc.branchPanel)) MetaParts.Focus(FirstAnswer(npc));
					})
					.WithResult(() => Speech(npc), was => Speech(npc) == was ? null : Speech(npc)));
			else b.AddItem(speech, GraphNodes.Text(() => Speech(npc)).WithLiveName());
			b.PopContext();

			if (!GraphBuilderControls.Shown(npc.branchPanel)) return;
			foreach (var slot in npc.branchPanel.slots)
				// The answer goes away with its list: back to what is said next.
				b.Button(slot.button, () => slot.text.text).Pressing(slot.button, () => MetaParts.Focus(npc.button));
		}

		private static string Shown(TMPro.TMP_Text text) => GraphBuilderControls.Shown(text) ? text.text : null;
		private static string Speech(NPCPanel npc) => npc.textTyper.textMesh.text;

		private static Component FirstAnswer(NPCPanel npc) => npc.branchPanel.slots.FirstOrDefault(GraphBuilderControls.Shown)?.button;
	}

	/// <summary>
	/// The choice of the player character's gender before the first visit home (the game's
	/// GenderPickPopup): two pictures, named here. The game's narrator and the player's hands
	/// follow it, and the options can change it later.
	/// </summary>
	public sealed class GenderPickScreen: PopupScreen<GenderPickPopup> {
		public GenderPickScreen() : base(close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, GenderPickPopup popup) {
			Reader(b, popup).Skip(popup.hideButton)
				.On<GenderPickSlot>(slot => b.Button(slot.button, () => ControlLabels.Of(slot.button)
					?? Loc.T(slot.gender == 1 ? "meta.gender.female" : "meta.gender.male")))
				.Read(Content(popup));
			b.Close(popup.hideButton);
		}
	}

	/// <summary>
	/// The film at the end of a won Queen's Hand trial, a scene of its own. It plays by itself for
	/// about half a minute; the game skips it when its Cancel key (Escape unless the player changed
	/// it) is held for two seconds, and listens to the key itself. The screen says so when it
	/// opens, and again on a tap of Escape.
	/// </summary>
	public sealed class IronmanCutsceneScreen: ViewScreen<IronmanEndCutsceneController> {
		public override int Layer => Layers.Base;

		protected override IronmanEndCutsceneController Locate()
			=> SceneManager.GetActiveScene().buildIndex == Scenes.IronmanCutsceneIndex
				? Object.FindObjectOfType<IronmanEndCutsceneController>()
				: null;

		protected override bool IsShown(IronmanEndCutsceneController view) => view.gameObject.activeInHierarchy && !view.isFinished;
		protected override string Title(IronmanEndCutsceneController view) => Loc.T("meta.cutscene.title");
		protected override void Close(IronmanEndCutsceneController view) => Tts.Speak(Skip(), interrupt: true);
		protected override void Build(GraphBuilder b, IronmanEndCutsceneController view) => b.Line("cutscene:skip", Skip);

		private static string Skip()
			=> Loc.T("meta.cutscene.skip", new { key = Eremite.MB.InputService.GetBindingsName(Eremite.MB.InputConfig.Cancel) });
	}
}
