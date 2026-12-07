using Eremite;
using Eremite.Buildings;
using Eremite.MapObjects;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// The brackets on a construction site, a resource deposit or a lake: raise or lower its
	/// priority, as the plus and minus buttons of the game's priority widget do. With Shift, the
	/// same change for every one of that kind, as the game does when its "more" modifier is held.
	///
	/// A map shortcut with no panel open, so it calls the services the widget calls
	/// (<c>BasePriorityPanel.OnPlusClicked</c> / <c>OnMinusClicked</c>, then
	/// <c>ConstructionPriorityPanel</c>, <c>DepositPriorityPanel</c> or <c>LakePriorityPanel</c>
	/// <c>.ChangePriority</c>), with the widget's own range check first.
	/// </summary>
	internal static class MapPriority {
		// BasePriorityPanel.RefreshButtons: minus works above -5, plus below 5.
		private const int Lowest = -5;
		private const int Highest = 5;

		/// <summary>Change the priority of what is on the tile by <paramref name="delta"/>, and
		/// speak the result. False when the tile holds nothing with a priority.</summary>
		public static bool TryAdjust(TileInfo tile, int delta, bool all) {
			if (tile == null || tile.Hidden) return false;
			if (tile.Deposit != null) {
				var deposit = tile.Deposit;
				Adjust(deposit.State.prio, delta, all, deposit.Model.displayName.Text, value => {
					// DepositPriorityPanel.ChangePriority
					if (all) GameMB.DepositsService.ChangeGlobalPriorityTo(deposit, value);
					else GameMB.DepositsService.ChangePriorityTo(deposit, value);
				});
				return true;
			}
			if (tile.Lake != null) {
				var lake = tile.Lake;
				Adjust(lake.State.prio, delta, all, lake.Model.displayName.Text, value => {
					// LakePriorityPanel.ChangePriority
					if (all) GameMB.LakesService.ChangeGlobalPriorityTo(lake, value);
					else GameMB.LakesService.ChangePriorityTo(lake, value);
				});
				return true;
			}
			var building = tile.Building;
			if (building != null && !building.IsFinished()) {
				Adjust(building.BuildingState.constructionPriority, delta, all, building.DisplayName, value => {
					// ConstructionPriorityPanel.ChangePriority
					if (all) GameMB.BuildingsService.ChangeGlobalPriorityTo(building, value);
					else GameMB.BuildingsService.ChangePriorityTo(building, value);
				});
				return true;
			}
			return false;
		}

		// BasePriorityPanel.ChangePrio: the new value is the object's own priority plus or minus one,
		// and nothing happens past the ends, where the widget's button is disabled.
		private static void Adjust(int current, int delta, bool all, string name, System.Action<int> change) {
			int value = current + delta;
			if (value < Lowest || value > Highest) {
				MapToolsRegistration.Say(Loc.T(delta > 0 ? "maptools.priority.maximum" : "maptools.priority.minimum"));
				return;
			}
			change(value);
			string level = Format(value);
			MapToolsRegistration.Say(all
				? Loc.T("maptools.priority.all", new { name, value = level })
				: Loc.T("maptools.priority.set", new { value = level }));
		}

		private static string Format(int value) {
			if (value == Lowest) return Loc.T("maptools.priority.lowest");
			if (value == Highest) return Loc.T("maptools.priority.highest");
			if (value == 0) return Loc.T("maptools.priority.default");
			return value.ToString(System.Globalization.CultureInfo.CurrentCulture);
		}
	}
}
