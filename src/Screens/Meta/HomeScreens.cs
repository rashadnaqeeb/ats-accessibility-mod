using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite.Controller;
using Eremite.Intro;
using Eremite.Narration.UI;
using Eremite.WorldMap;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// The player's home in the citadel (the game's HomePopup): a conversation. The first line is
	/// what is being said; Enter on it goes on, where there is more. When the game asks for an
	/// answer, the answers follow it and focus lands on the first. The conversation is left by an
	/// answer, as in the game, which refuses Escape here. Tab goes to the room: the decorations the
	/// player has won, which the game shows around the one who speaks.
	/// </summary>
	public sealed class HomeScreen: PopupScreen<HomePopup> {
		public HomeScreen() : base(titleKey: "meta.home.title") { }

		// The speech is the only button, but Enter on a decoration in the room must not go on with
		// the conversation behind the player's back.
		public override bool EnterDoesOnlyOption => false;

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

			if (GraphBuilderControls.Shown(npc.branchPanel))
				foreach (var slot in npc.branchPanel.slots)
					// The answer goes away with its list: back to what is said next.
					b.Button(slot.button, () => slot.text.text).Pressing(slot.button, () => MetaParts.Focus(npc.button));

			b.BeginStop("room");
			b.Line("home:room", () => Loc.T("meta.home.title")).WithLook(() => Room);
			foreach (var decoration in Decorations(popup))
				b.Line("home:" + decoration.Name, () => decoration.displayName.Text)
					.WithDetails(Details.OfText(() => decoration.displayName.Text, () => decoration.description.Text))
					.WithLook(() => decoration);
		}

		public override IEnumerable<object> LookThings {
			get {
				yield return View?.npcPanel;
				yield return Room;
			}
		}

		private static readonly Looks.LookKey Room = new Looks.LookKey("home/Empty room");

		// The ones the game shows. Of a set, such as the uniforms, that is the best one won.
		private static IEnumerable<CapitalHomeDecorationModel> Decorations(HomePopup popup) {
			foreach (var decoration in popup.decorations) {
				if (decoration is HomeDecoration one && one.gameObject.activeSelf) yield return one.model;
				if (decoration is HomeDecorationSet set)
					foreach (var element in set.elements)
						if (element.gameObject.activeSelf) yield return element.model;
			}
		}

		private static string Shown(TMPro.TMP_Text text) => GraphBuilderControls.Shown(text) ? text.text : null;
		private static string Speech(NPCPanel npc) => npc.textTyper.textMesh.text;

		private static Component FirstAnswer(NPCPanel npc) => npc.branchPanel.slots.FirstOrDefault(GraphBuilderControls.Shown)?.button;
	}

	/// <summary>
	/// The film at the end of a won Queen's Hand trial, a scene of its own. It plays by itself for
	/// about half a minute, and there is nothing to press.
	/// </summary>
	public sealed class IronmanCutsceneScreen: ViewScreen<IronmanEndCutsceneController> {
		public override int Layer => Layers.Base;

		protected override IronmanEndCutsceneController Locate()
			=> SceneManager.GetActiveScene().buildIndex == Scenes.IronmanCutsceneIndex
				? Object.FindObjectOfType<IronmanEndCutsceneController>()
				: null;

		protected override bool IsShown(IronmanEndCutsceneController view) => view.gameObject.activeInHierarchy && !view.isFinished;
		protected override string Title(IronmanEndCutsceneController view) => Loc.T("meta.cutscene.title");
		protected override void Close(IronmanEndCutsceneController view) { }
		protected override void Build(GraphBuilder b, IronmanEndCutsceneController view) { }
	}
}
