using Eremite;

namespace ATSAccessibility.Events {
	/// <summary>
	/// The world map's events. The game announces almost nothing there by itself: it has no news
	/// or alert list, and what happens opens a popup, whose screen says it. What is left is the
	/// cycle's calendar moving because of a world event or a modifier.
	/// </summary>
	internal static class WorldEvents {
		public static void Register() {
			GameEvents.WorldMap("world_calendar", "world", "events.setting.world_calendar", e =>
				e.On(WorldMB.WorldBlackboardService.OnWorldCalendarChanged, _ => {
					var cycle = MB.WorldStateService.Cycle;
					e.Say(Loc.T("events.world.calendar", new { year = cycle.year, years = cycle.yearsInCycle }));
				}));
		}
	}
}
