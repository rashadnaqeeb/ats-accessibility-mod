using ATSAccessibility.Screens.WorldMap;
using Eremite;

namespace ATSAccessibility.Events {
	/// <summary>
	/// The world map's events. The game announces almost nothing there by itself: it has no news
	/// or alert list, and what happens opens a popup, whose screen says it. What is left is the
	/// cycle: a new one starting, and its calendar moving because of a world event or a modifier.
	/// The cycle line itself is the world map's own readout.
	/// </summary>
	internal static class WorldEvents {
		public static void Register() {
			// The moment the game lets go of the map after a cycle's end: the storm has passed and
			// the new world is there. A frame later, so every listener of the game has caught up.
			GameEvents.WorldMap("new_cycle", "world", "events.setting.new_cycle", e =>
				e.On(WorldMB.WorldBlackboardService.OnCycleEndPhase, phase => {
					if (phase != CycleEndPhase.CycleEnded) return;
					e.Defer(() => e.Say(Loc.T("worldmap.cycleend.new", new { cycle = WorldReadouts.Cycle() })));
				}));

			// After a won Queen's Hand trial the world map shows a banner over its calendar telling
			// the player to enter the Citadel. Said once per visit, in the banner's own words, once
			// the grace after loading is over and the calendar has written it.
			GameEvents.WorldMap("trial_complete", "world", "events.setting.trial_complete", e => {
				bool done = false;
				e.Every(0.5, () => {
					if (done || e.Starting) return;
					if (e.Age > 15) { done = true; return; } // the banner never came: nothing to say
					if (!MB.IsIronman || !MB.IronmanService.IsIronmanWon() || MB.IronmanService.HasSeenCutscene()) {
						done = true;
						return;
					}
					var calendar = WorldViews.Calendar;
					string text = calendar != null && calendar.finishHeader != null ? calendar.finishHeader.text : null;
					if (string.IsNullOrEmpty(text)) return;
					done = true;
					e.Say(text);
				});
			});

			GameEvents.WorldMap("world_calendar", "world", "events.setting.world_calendar", e =>
				e.On(WorldMB.WorldBlackboardService.OnWorldCalendarChanged, _ => e.Say(WorldReadouts.Cycle())));
		}
	}
}
