using System.Collections.Generic;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Controller;
using Eremite.WorldMap;
using Eremite.WorldMap.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// The citadel (the game's CapitalHUD): the Smoldering City the world map opens, a view of its
	/// own over the same scene and not a popup. Tab stops: its windows (upgrades, deeds, home and
	/// whatever else the game puts there), each with the mark the game shows on it; the level and
	/// the highest seal reforged; the currencies; the city's structures. Escape goes back to the world map.
	/// </summary>
	public sealed class CitadelScreen: ViewScreen<CapitalHUD> {
		public override bool IsPlayerWindow => true;

		// The citadel is a switched-off branch of the world map's scene, held by nothing public.
		protected override CapitalHUD Locate()
			=> SceneManager.GetActiveScene().buildIndex == Scenes.WorldMapIndex ? UnityEngine.Object.FindObjectOfType<CapitalHUD>(true) : null;

		// Once Close is pressed the game greys it and fades out for a second.
		protected override bool IsShown(CapitalHUD view) => view.gameObject.activeInHierarchy && view.closeButton.interactable;

		public override IEnumerable<object> LookThings { get { yield return new Looks.LookKey("city/whole view"); } }

		protected override string Title(CapitalHUD view) => Loc.T("meta.citadel.title");
		protected override Component CloseControl(CapitalHUD view) => view.closeButton;

		protected override void Build(GraphBuilder b, CapitalHUD view) {
			b.BeginStop("windows");
			IronmanEnding.Build(b);
			var seal = view.GetComponentInChildren<HighestWonSealHUD>(false);
			// The level and experience sit under a "Stats" header in a panel of their own.
			MetaParts.Windows(b, new ViewReader(b).Skip(view.closeButton, view.levelText.transform.parent, seal)).Read(view.transform);

			b.BeginStop("level");
			b.Text(view.levelText);
			b.Text(view.expText);
			// "Highest Reforged Seal", then its name.
			if (seal != null) b.Line(seal).WithControlDetails(seal);
			MetaParts.Owned(b);

			b.BeginStop("city").PushContext(Loc.T("meta.citadel.city"), Loc.T("common.role.list"));
			foreach (var structure in MB.Settings.capitalStructures)
				b.Line("structure:" + structure.Name, () => Spoken.Join(structure.displayName.Text,
						GameData.Text("WorldUI_CapitalStructure_Level", WorldMB.CapitalService.GetStructureLevel(structure)))).WithLook(() => structure);
			b.PopContext();

			b.BeginStop("buttons");
			b.Close(view.closeButton);
		}
	}
}
