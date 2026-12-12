using System.Collections.Generic;
using ATSAccessibility.Map.Scanner;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings;
using Eremite.Characters.Villagers;
using Eremite.Model;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// Where a species' villagers work, opened by Enter on its row of the species table: a line for
	/// each building and job, in the game's words for both, with how many: "Woodcutter x2,
	/// Woodcutters' Camp" (the game has no plural for most jobs). The most first; then those with
	/// no workplace, by their job too. Enter on a building closes the list onto the map and jumps
	/// the cursor there (Backspace on the map brings it back). Space reads the building's page. A
	/// child of the map screen; Escape closes it.
	/// </summary>
	internal sealed class WorkplacesScreen: Screen {
		private sealed class Line {
			public Building Building;
			public ProfessionModel Profession;
			public int Count;
		}

		// Only the species is kept: the game runs on while the list is open, so each render gathers
		// the villagers anew.
		private readonly RaceModel _race;

		private WorkplacesScreen(RaceModel race) {
			_race = race;
		}

		/// <summary>Open the list for a species, or say there is nobody when it has no villagers.</summary>
		public static void Open(RaceModel race) {
			if (Gather(race.Name).Count == 0) {
				Tts.Speak(Loc.T("settlement.species.works.none"), interrupt: true);
				return;
			}
			ScreenManager.Current?.PushChild(new WorkplacesScreen(race));
		}

		// The species' living villagers, one line per workplace and job; those with no workplace
		// last, one line per job.
		private static List<Line> Gather(string race) {
			var placed = new List<Line>();
			var free = new List<Line>();
			if (!GameMB.VillagersService.Races.TryGetValue(race, out var villagers)) return placed;
			foreach (Villager villager in villagers) {
				if (villager == null || !villager.state.isAlive || villager.professionModel == null) continue;
				Building building = villager.HasWorkplace() && GameMB.BuildingsService.HasBuilding(villager.state.workId)
					? villager.GetWorkplace() : null;
				var into = building != null ? placed : free;
				Line line = null;
				foreach (Line l in into)
					if (l.Building == building && l.Profession == villager.professionModel) { line = l; break; }
				if (line == null) into.Add(line = new Line { Building = building, Profession = villager.professionModel });
				line.Count++;
			}
			placed.Sort((a, b) => b.Count != a.Count ? b.Count - a.Count : string.CompareOrdinal(a.Building.DisplayName, b.Building.DisplayName));
			free.Sort((a, b) => b.Count - a.Count);
			placed.AddRange(free);
			return placed;
		}

		public override string Key => "settlement.workplaces";
		public override string ScreenName => _race.pluralName.Text;
		public override bool IsActive() => false; // only ever a child screen

		// Closing on a jump lands on the map, not back on the species' row.
		public override bool IsPlayerWindow => _jumped;
		private bool _jumped;

		public override IEnumerable<ElementAction> GetActions() {
			yield return new ElementAction(ActionIds.Back, () => Close());
		}

		private void Close() => ParentScreen?.RemoveChild(this);

		// A line is known by its building and job, not by its place in the list, so the focus stays
		// on it when another line's count overtakes it.
		public override void Build(GraphBuilder b) {
			var lines = Gather(_race.Name);
			if (lines.Count == 0) {
				// The last of them died or left while the list was open.
				b.AddItem(ControlId.Structural("workplaces:none"), GraphNodes.Text(() => Loc.T("settlement.species.works.none")));
				return;
			}
			foreach (Line line in lines) {
				string job = line.Profession.displayName.Text;
				if (line.Building == null) {
					b.AddItem(ControlId.Structural("workplaces:free:" + line.Profession.Name),
						GraphNodes.Text(() => Loc.T("settlement.species.works.free", new { count = line.Count, profession = job })));
					continue;
				}
				var node = GraphNodes.Button(
					() => Loc.T("settlement.species.works.place", new { count = line.Count, profession = job, building = line.Building.DisplayName }),
					() => Go(line.Building));
				node.OnDetails = Details.Of(line.Building);
				node.Look = () => line.Building;
				b.AddItem(ControlId.Structural("workplaces:" + line.Building.Id + ":" + line.Profession.Name), node);
			}
		}

		// Back to the map, and the cursor to the building, as the scanner's jump does (Backspace on
		// the map brings it back).
		private void Go(Building building) {
			if (building == null || !GameMB.BuildingsService.HasBuilding(building.Id)) {
				Close();
				return;
			}
			var position = SettlementScan.Pos(Map.Tools.Footprint.Landing(building));
			_jumped = true;
			Map.SettlementMap.Screen?.OnReturn(() => Scanners.Settlement.JumpCursor(position));
			Close();
		}
	}
}
