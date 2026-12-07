using ATSAccessibility.Map;
using ATSAccessibility.UI.Controls;
using Eremite;
using Eremite.WorldMap;
using UnityEngine;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// The way to the ending of a won Queen's Hand trial. The game lights up the Smoldering City on
	/// the world map and plays the film when the city itself is clicked (IronmanCitadelHelper, an
	/// object over the hex), where a click on the hex would open the citadel. So the city's hex
	/// says that the ending waits there, and Enter on it clicks that object for as long as the
	/// game has it lit.
	/// </summary>
	internal static class IronmanEnding {
		public static void Register() {
			HexReadout.Add("ironman_ending", 310, hex => hex.IsCapital && Waiting ? Loc.T("meta.ironman.ending") : null);
			HexMap.AddActivator(100, hex => {
				if (!hex.IsCapital || !Waiting) return false;
				var city = Object.FindObjectOfType<IronmanCitadelHelper>();
				return city != null && city.clickCollider.enabled && Press.Left(city);
			});
		}

		private static bool Waiting => MB.IsIronman && MB.IronmanService.IsIronmanWon() && !MB.IronmanService.HasSeenCutscene();
	}
}
