using Eremite;
using UnityEngine.InputSystem;
using Eremite.Buildings;
using Eremite.MapObjects;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// Minus and Equals (and the numpad's minus and plus) on a construction site, a resource
	/// deposit or a lake: lower or raise its priority one step, as the minus and plus buttons of the
	/// game's priority widget do. Ctrl goes straight to the lowest or highest. Shift makes the same
	/// change for every one of that kind, as the game does when its "more" modifier is held.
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

		public static void RegisterInput() {
			Bind("lower", -1, false, false, Key.Minus, Key.NumpadMinus);
			Bind("raise", +1, false, false, Key.Equals, Key.NumpadPlus);
			Bind("lowerAll", -1, false, true, Key.Minus, Key.NumpadMinus);
			Bind("raiseAll", +1, false, true, Key.Equals, Key.NumpadPlus);
			Bind("lowest", -1, true, false, Key.Minus, Key.NumpadMinus);
			Bind("highest", +1, true, false, Key.Equals, Key.NumpadPlus);
			Bind("lowestAll", -1, true, true, Key.Minus, Key.NumpadMinus);
			Bind("highestAll", +1, true, true, Key.Equals, Key.NumpadPlus);
		}

		// loc-used: maptools.bind.priority.*
		private static void Bind(string name, int direction, bool extreme, bool all, Key key, Key numpad) {
			SettlementMap.Keys.Register("settlement.tools.priority." + name, "maptools.bind.priority." + name, () => {
				var tile = SettlementMap.Cursor.Tile;
				if (tile != null && !TryAdjust(tile, direction, all, extreme))
					MapToolsRegistration.Say(Loc.T("maptools.priority.none"));
			}).HelpAs("maptools.bind.priority." + (extreme ? "limit" : "step") + (all ? "All" : "")).AddBinding(key, ctrl: extreme, shift: all).AddBinding(numpad, ctrl: extreme, shift: all);
		}

		/// <summary>Change the priority of what is on the tile one step in <paramref name="delta"/>'s
		/// direction, or with <paramref name="extreme"/> to that end of the range, and speak the
		/// result. False when the tile holds nothing with a priority.</summary>
		public static bool TryAdjust(TileInfo tile, int delta, bool all, bool extreme) {
			if (tile == null || tile.Hidden) return false;
			if (tile.Deposit != null) {
				var deposit = tile.Deposit;
				// "All" is every deposit of the same good, whatever its kind, so the good names them.
				Adjust(deposit.State.prio, delta, all, extreme, deposit.Model.production.DisplayName, value => {
					// DepositPriorityPanel.ChangePriority
					if (all) GameMB.DepositsService.ChangeGlobalPriorityTo(deposit, value);
					else GameMB.DepositsService.ChangePriorityTo(deposit, value);
				});
				return true;
			}
			if (tile.Lake != null) {
				var lake = tile.Lake;
				Adjust(lake.State.prio, delta, all, extreme, lake.Model.production.DisplayName, value => {
					// LakePriorityPanel.ChangePriority
					if (all) GameMB.LakesService.ChangeGlobalPriorityTo(lake, value);
					else GameMB.LakesService.ChangePriorityTo(lake, value);
				});
				return true;
			}
			var building = tile.Building;
			if (building != null && !building.IsFinished()) {
				Adjust(building.BuildingState.constructionPriority, delta, all, extreme, building.DisplayName, value => {
					// ConstructionPriorityPanel.ChangePriority
					if (all) GameMB.BuildingsService.ChangeGlobalPriorityTo(building, value);
					else GameMB.BuildingsService.ChangePriorityTo(building, value);
				});
				return true;
			}
			return false;
		}

		// BasePriorityPanel.ChangePrio: the new value is the object's own priority plus or minus one,
		// and nothing happens past the ends, where the widget's button is disabled. The way to an end
		// is the same calls with that end's value. For every one of the kind, the end is set even
		// when this one is there already: the others may not be.
		private static void Adjust(int current, int delta, bool all, bool extreme, string name, System.Action<int> change) {
			int value = extreme ? (delta > 0 ? Highest : Lowest) : current + delta;
			if (value < Lowest || value > Highest || (value == current && !all)) {
				MapToolsRegistration.Say(Loc.T(delta > 0 ? "maptools.priority.maximum" : "maptools.priority.minimum"));
				return;
			}
			change(value);
			Eremite.MB.SoundsManager.PlayButtonSound(); // the panel's plus or minus click
			string level = Format(value);
			MapToolsRegistration.Say(all
				? Loc.T("maptools.priority.all", new { name, value = level })
				: Loc.T("maptools.priority.set", new { value = level }));
		}

		internal static string Format(int value) {
			if (value == Lowest) return Loc.T("maptools.priority.lowest");
			if (value == Highest) return Loc.T("maptools.priority.highest");
			if (value == 0) return Loc.T("maptools.priority.default");
			return UI.Tooltips.GameData.Signed(value);
		}
	}
}
