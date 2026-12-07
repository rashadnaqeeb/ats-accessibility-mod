using ATSAccessibility.Map;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite.WorldMap;
using Eremite.WorldMap.CycleEnd;
using UnityEngine;

namespace ATSAccessibility.Screens.WorldMap {
	/// <summary>
	/// The end of a cycle as it plays out: after "End The Cycle" the game locks its input, lets
	/// the Blightstorm pass over the map and makes a new world, about ten seconds with nothing to
	/// do. The game marks that stretch itself (its CycleEndInputBlocker covers the screen), and
	/// this screen stands for it: it says what is happening, keeps the map's keys off as the game
	/// keeps the mouse off, and when the new cycle is there says so, with the new cycle's year.
	/// </summary>
	public sealed class CycleEndingScreen: ViewScreen<CycleEndInputBlocker> {
		protected override CycleEndInputBlocker Locate() => WorldViews.Get<CycleEndInputBlocker>();

		// The blocker's own image, switched on when the sequence starts and off when the cycle
		// has ended.
		protected override bool IsShown(CycleEndInputBlocker view) => view.blend != null && view.blend.enabled;

		protected override string Title(CycleEndInputBlocker view) => Loc.T("worldmap.cycleend.ending");

		protected override void Build(GraphBuilder b, CycleEndInputBlocker view) {
			b.BeginStop("ending");
			b.Line("worldmap:cycleend:ending", () => Loc.T("worldmap.cycleend.ending.text"));
		}

		// The game started this, so it queues behind whatever is being said.
		public override void OnPop() {
			base.OnPop();
			if (HexMap.Loaded) Tts.Speak(Loc.T("worldmap.cycleend.new", new { cycle = WorldReadouts.Cycle() }));
		}
	}

	/// <summary>
	/// Enter on the capital after a won Queen's Hand trial. The game then puts a click area over
	/// the citadel on the map (IronmanCitadelHelper) that starts the ending, and a mouse click
	/// lands on it before it reaches the map's field. Enter sends that same click while the game
	/// has the area switched on; otherwise the hex is clicked as always and the city opens.
	/// </summary>
	internal static class IronmanEnding {
		public static bool Activate(HexInfo hex) {
			if (hex == null || !hex.IsCapital) return false;
			var helper = WorldViews.InScene<IronmanCitadelHelper>();
			if (helper == null || helper.clickCollider == null || !helper.clickCollider.enabled) return false;
			return Press.Left(helper);
		}
	}
}
