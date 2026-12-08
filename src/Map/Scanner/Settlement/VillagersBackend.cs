using System.Collections.Generic;
using Eremite;
using Eremite.Characters.Villagers;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// The villagers, each where it stands right now: a subcategory per species, an item per
	/// profession. A villager moves, so its entry is put on its live tile every time the scanner
	/// lands on it.
	/// </summary>
	internal sealed class VillagersBackend: IScanBackend, IScanDetails {
		private readonly SettlementScanner _scanner;

		public VillagersBackend(SettlementScanner scanner) {
			_scanner = scanner;
		}

		public string Name => "settlement.villagers";

		private static bool Present(Villager villager)
			=> villager != null && !villager.Destroyed && villager.state != null && villager.state.isAlive;

		private static ScanPos PositionOf(Villager villager) => SettlementScan.Pos(villager.Position.ToGrid());

		// "Beaver, Woodcutter": the species is said too, because "all" mixes them.
		private static string NameOf(Villager villager)
			=> Loc.T("scanner.settlement.villager", new {
				race = villager.raceModel.displayName.Text,
				profession = villager.professionModel.displayName.Text,
			});

		public IEnumerable<ScanEntry> Scan() {
			foreach (var villager in GameMB.VillagersService.Villagers.Values) {
				if (!Present(villager) || villager.raceModel == null || villager.professionModel == null) continue;
				string race = villager.raceModel.Name;
				yield return new ScanEntry {
					Backend = this,
					Data = villager,
					Position = PositionOf(villager),
					Category = SettlementScanner.Villagers,
					Subcategory = _scanner.HasSub(SettlementScanner.Villagers, race) ? race : ScanTaxonomy.All,
					ItemName = NameOf(villager),
					Key = "villager:" + villager.Id,
				};
			}
		}

		public bool Validate(ScanEntry entry, ScanPos? cursor) {
			var villager = (Villager)entry.Data;
			if (!Present(villager)) return false;
			entry.Position = PositionOf(villager);
			return true;
		}

		public string FormatName(ScanEntry entry) => NameOf((Villager)entry.Data);

		// The villager's own details, not those of the tile it happens to stand on.
		public bool Details(ScanEntry entry, bool quick) {
			var villager = (Villager)entry.Data;
			if (!Present(villager) || !UI.Tooltips.Details.Knows(villager)) return false;
			if (quick) return UI.Tooltips.Details.SayQuick(villager);
			UI.Tooltips.Details.Open(villager);
			return true;
		}
	}
}
