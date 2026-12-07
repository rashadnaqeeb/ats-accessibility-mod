using System;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Controller;
using Eremite.Narration.UI;
using Eremite.WorldMap;
using Eremite.WorldMap.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// The citadel (the game's CapitalHUD): the Smoldering City the world map opens, a view of its
	/// own over the same scene and not a popup. Tab stops: its windows (upgrades, deeds, home and
	/// whatever else the game puts there), each with the mark the game shows on it; the level and
	/// the currencies; the city's structures. Escape goes back to the world map.
	/// </summary>
	public sealed class CitadelScreen: ViewScreen<CapitalHUD> {
		public override bool IsPlayerWindow => true;

		// The citadel is a switched-off branch of the world map's scene, held by nothing public.
		protected override CapitalHUD Locate()
			=> SceneManager.GetActiveScene().buildIndex == Scenes.WorldMapIndex ? UnityEngine.Object.FindObjectOfType<CapitalHUD>(true) : null;

		// Once Close is pressed the game greys it and fades out for a second.
		protected override bool IsShown(CapitalHUD view) => view.gameObject.activeInHierarchy && view.closeButton.interactable;

		protected override string Title(CapitalHUD view) => Loc.T("meta.citadel.title");
		protected override Component CloseControl(CapitalHUD view) => view.closeButton;

		protected override void Build(GraphBuilder b, CapitalHUD view) {
			b.BeginStop("windows");
			new ViewReader(b).Skip(view.closeButton, view.levelText, view.expText)
				.On<WorldCurrenciesBar>(_ => { })
				.On<CapitalUpgradesPopupButton>(o => b.Button(o.button).WithValue(() => Mark(o.indicator, "meta.citadel.upgrades")))
				.On<CapitalGoalsButton>(o => Window(b, o.button, o.GetTooltipDesc).WithValue(() => Mark(o.amountCounter, "meta.citadel.deeds")))
				.On<HomePopupButton>(o => Window(b, o.button, o.GetTooltipDesc)
					.WithValue(() => o.topicsMarker.activeSelf ? Loc.T("meta.citadel.home") : null))
				.On<CustomGamePopupButton>(o => Window(b, o.button, o.GetTooltipDesc))
				.On<DailyChallengePopupButton>(o => Window(b, o.button, o.GetTooltipDesc))
				.Read(view.transform);

			b.BeginStop("level");
			b.Text(view.levelText);
			b.Text(view.expText);
			MetaParts.Owned(b);

			b.BeginStop("city").PushContext(Loc.T("meta.citadel.city"), Loc.T("common.role.list"));
			foreach (var structure in MB.Settings.capitalStructures)
				b.Line("structure:" + structure.Name, () => Spoken.Join(structure.displayName.Text,
						GameData.Text("WorldUI_CapitalStructure_Level", WorldMB.CapitalService.GetStructureLevel(structure))))
					.WithDetails(Details.OfText(() => structure.displayName.Text, structure.GetDesc));
			b.PopContext();

			b.BeginStop("buttons");
			b.Close(view.closeButton);
		}

		// A window the player may not have unlocked: the game greys its button and says why in a tooltip.
		private static NodeVtable Window(GraphBuilder b, Button button, Func<string> locked)
			=> b.Button(button).WithRefusal(() => button.interactable ? null : locked());

		// The number the game hangs on a button, with what it counts. An ironman profile's mark is
		// an exclamation mark, which counts nothing.
		private static string Mark(TMPro.TMP_Text number, string labelKey) {
			if (!GraphBuilderControls.Shown(number)) return null;
			return int.TryParse(number.text, out int count) ? Loc.T(labelKey, new { count }) : Loc.T("meta.citadel.affordable");
		}
	}
}
