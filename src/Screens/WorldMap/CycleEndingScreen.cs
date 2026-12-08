using ATSAccessibility.Map;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite.WorldMap.CycleEnd;

namespace ATSAccessibility.Screens.WorldMap {
	/// <summary>
	/// The end of a cycle as it plays out: after "End The Cycle" the game hides its windows, locks
	/// its input, lets the Blightstorm pass over the map and makes a new world, about twelve
	/// seconds with nothing to do. The game marks that stretch itself (its CycleEndInputBlocker
	/// covers the screen), and this screen stands for it: it describes the animation and keeps the
	/// map's keys off as the game keeps the mouse off. It is over every popup, for one left open
	/// under the cycle summary is hidden until the end. The new cycle is announced by the event
	/// dispatcher.
	/// </summary>
	public sealed class CycleEndingScreen: ViewScreen<CycleEndInputBlocker> {
		public override int Layer => Layers.Overlay;

		protected override CycleEndInputBlocker Locate() => WorldViews.Get<CycleEndInputBlocker>();

		// The blocker's own image, switched on when the sequence starts and off when the cycle
		// has ended.
		protected override bool IsShown(CycleEndInputBlocker view) => view.blend != null && view.blend.enabled;

		// Nothing to search in one line: letters do nothing here, as the game takes none.
		public override bool AllowsTypeahead => false;

		protected override void Build(GraphBuilder b, CycleEndInputBlocker view) {
			b.BeginStop("ending");
			b.Line("worldmap:cycleend:ending", () => Loc.T("worldmap.cycleend.animation"));
		}

		// "New cycle" is not said here: it is a game event, and the event dispatcher says it at
		// the moment this screen goes (src/Events, world map event "new_cycle"), with this area's
		// string and WorldReadouts.Cycle.
		// loc-used: worldmap.cycleend.new
	}
}
