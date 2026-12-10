using System;
using System.Collections.Generic;
using ATSAccessibility.Input;
using ATSAccessibility.Map;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using Eremite;
using Eremite.WorldMap.UI;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Screens.WorldMap {
	/// <summary>
	/// The world map's one-key tools, live while the hex cursor has the keyboard:
	/// D whether the cursor's hex can be embarked on and the way to the town a caravan leaves
	/// from, Shift+D the cursor to that town, T the cycle, S the seals, R the citadel resources, L the citadel level, Shift+E the
	/// game's own end-of-cycle button.
	///
	/// T, S, R and L also work with Alt everywhere on the world map, under the embark screen and
	/// every window, where the plain letters belong to the type-ahead.
	///
	/// Every number is read from the game when the key is pressed.
	/// </summary>
	internal static class WorldMapKeys {
		public static void RegisterInput() {
			HexMap.Keys.Register("worldmap.readout.embark", "worldmap.bind.readout.embark",
				() => Say(One(WorldReadouts.Embark(HexMap.Cursor.Hex)))).AddBinding(Key.D);
			// Shift+D: to the town a caravan leaves from, the one D gives the way to.
			HexMap.Keys.Register("worldmap.cursor.lastTown", "worldmap.bind.cursor.lastTown",
				() => Map.Scanner.Scanners.World.JumpCursor(Map.Scanner.WorldScanner.Pos(WorldMB.WorldMapService.FindLastTown().field))).AddBinding(Key.D, shift: true);
			Readout("cycle", "worldmap.bind.readout.cycle", "worldmap.bind.readout.cycleAnywhere", Key.T, () => One(WorldReadouts.Cycle()));
			Readout("seals", "worldmap.bind.readout.seals", "worldmap.bind.readout.sealsAnywhere", Key.S, WorldReadouts.Seals);
			Readout("currencies", "worldmap.bind.readout.currencies", "worldmap.bind.readout.currenciesAnywhere", Key.R, WorldReadouts.Currencies);
			Readout("level", "worldmap.bind.readout.level", "worldmap.bind.readout.levelAnywhere", Key.L, () => One(WorldReadouts.Level()));

			HexMap.Keys.Register("worldmap.cycle.end", "worldmap.bind.cycle.end", EndCycle).AddBinding(Key.E, shift: true);
		}

		// One readout on two keys: the plain letter on the map, and Alt with it everywhere on the
		// world map, where the map's own keys are off.
		private static void Readout(string name, string labelKey, string anywhereLabelKey, Key letter, Func<IEnumerable<string>> read) {
			HexMap.Keys.Register("worldmap.readout." + name, labelKey, () => Say(read())).AddBinding(letter);
			InputManager.Register("worldmap.readout." + name + "Anywhere", anywhereLabelKey, InputCategory.WorldMapAnywhere,
				() => Say(read())).AddBinding(letter, alt: true);
		}

		// A readout answers its key, so its first line interrupts; further lines queue behind it.
		private static void Say(IEnumerable<string> lines) {
			if (!HexMap.Loaded) return;
			bool first = true;
			foreach (string line in lines) {
				if (string.IsNullOrWhiteSpace(line)) continue;
				Tts.Speak(line, interrupt: first);
				first = false;
			}
		}

		private static IEnumerable<string> One(string line) {
			yield return line;
		}

		// Shift+E: the calendar's own finish button, which opens the cycle summary (or, in the
		// Queen's Hand trial, the game's question about giving the trial up).
		private static void EndCycle() {
			var calendar = WorldViews.Calendar;
			string why = CycleStop.Refusal();
			if (calendar == null || !Press.Left(calendar.finishButton)) ControlNodes.Refuse();
			else if (why != null) ControlNodes.Refuse(() => why);
		}
	}
}
