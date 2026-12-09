using System;
using ATSAccessibility.Screens.WorldMap;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite.View.HUD.Goals;
using Eremite.View.Popups;

namespace ATSAccessibility.Screens.Common {
	/// <summary>
	/// The game menu in a settlement (Escape on the map). Its buttons, then, when the player tracks
	/// any, the tracked deeds the game shows beside them: in a settlement this is the only place it
	/// shows them. Each deed is its objective with its progress, as on the world map; Space reads
	/// the deed.
	/// </summary>
	internal sealed class GameMenuScreen: PopupScreen<GameMenuPopup> {
		public GameMenuScreen(Func<bool> keepPlace)
			: base(titleKey: "common.gamemenu.title", close: p => p.closeButton, content: p => p.closeButton.transform.parent, keepPlace: keepPlace) { }

		protected override void Build(GraphBuilder b, GameMenuPopup popup) {
			b.BeginStop("menu");
			base.Build(b, popup);

			var hud = popup.GetComponentInChildren<GoalsHUD>(true);
			if (hud == null || !GraphBuilderControls.Shown(hud.content)) return;
			b.BeginStop("deeds");
			var title = WorldParts.TextAt(hud.content, "HeaderText");
			b.PushContext(title != null ? title.text : Loc.T("worldmap.goals.name"), Loc.T("common.role.list"));
			foreach (var slot in hud.slots) {
				if (slot == null || slot.model == null || !GraphBuilderControls.Shown(slot)) continue;
				var goal = slot;
				b.Line(slot, () => goal.objectiveText.text).WithThing(() => goal.model);
			}
			b.PopContext();
		}
	}
}
