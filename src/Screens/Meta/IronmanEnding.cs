using ATSAccessibility.Map;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite;
using Eremite.WorldMap;
using UnityEngine;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// The way to the ending of a won Queen's Hand trial. The player enters the Smoldering City and
	/// clicks the citadel in its picture, which the game has lit (IronmanCitadelHelper), and the
	/// film plays. So the city's hex on the world map says that the ending waits there, and the
	/// city's screen begins with the citadel for as long as it does.
	/// </summary>
	internal static class IronmanEnding {
		public static void Register()
			=> HexReadout.Add("ironman_ending", 310, hex => hex.IsCapital && Waiting ? Loc.T("meta.ironman.ending") : null);

		public static void Build(GraphBuilder b) {
			if (!Waiting) return;
			// The citadel belongs to the city's picture, beside the HUD in the scene and held by nothing.
			var citadel = Object.FindObjectOfType<IronmanCitadelHelper>();
			if (citadel != null) b.Button(citadel, () => Loc.T("meta.ironman.enter")).WithValue(() => Loc.T("meta.ironman.ending"));
		}

		private static bool Waiting => MB.IsIronman && MB.IronmanService.IsIronmanWon() && !MB.IronmanService.HasSeenCutscene();
	}
}
