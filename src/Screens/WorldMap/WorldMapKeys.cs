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
	/// from, T the cycle, S the seals, R the citadel resources, L the citadel level, Shift+E the
	/// game's own end-of-cycle button, Shift+T the tutorials list in the HUD, Shift+C the citadel.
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
			Readout("cycle", "worldmap.bind.readout.cycle", "worldmap.bind.readout.cycleAnywhere", Key.T, () => One(WorldReadouts.Cycle()));
			Readout("seals", "worldmap.bind.readout.seals", "worldmap.bind.readout.sealsAnywhere", Key.S, WorldReadouts.Seals);
			Readout("currencies", "worldmap.bind.readout.currencies", "worldmap.bind.readout.currenciesAnywhere", Key.R, WorldReadouts.Currencies);
			Readout("level", "worldmap.bind.readout.level", "worldmap.bind.readout.levelAnywhere", Key.L, () => One(WorldReadouts.Level()));

			HexMap.Keys.Register("worldmap.cycle.end", "worldmap.bind.cycle.end", EndCycle).AddBinding(Key.E, shift: true);
			HexMap.Keys.Register("worldmap.tutorials.open", "worldmap.bind.tutorials.open", OpenTutorials).AddBinding(Key.T, shift: true);
			HexMap.Keys.Register("worldmap.citadel.open", "worldmap.bind.citadel.open", () => {
				foreach (var view in WorldViews.All<EnterCitadelButton>())
					if (GraphBuilderControls.Shown(view) && Press.Left(view.button)) return;
				ControlNodes.Refuse();
			}).AddBinding(Key.C, shift: true);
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
			if (calendar == null || !Press.Left(calendar.finishButton)) ControlNodes.Refuse();
		}

		// Shift+T: into the HUD's tutorials stop. The game keeps the list folded away behind a button;
		// when it is folded, that button is pressed first.
		private static void OpenTutorials() {
			var hud = WorldViews.Get<WorldTutorialsHUD>();
			if (hud == null || MB.IronmanService.IsIronmanMode || !GraphBuilderControls.Shown(hud.button)) {
				ControlNodes.Refuse();
				return;
			}
			if (!hud.IsShown && !Press.Left(hud.button)) {
				ControlNodes.Refuse();
				return;
			}
			// The top of the stop, wherever focus was in it last.
			Navigation.FocusNode(ControlNodes.Id(hud.button));
		}
	}
}
