using Eremite;
using Eremite.Characters;
using Eremite.Services;
using Eremite.MapObjects.UI;
using UnityEngine;

namespace ATSAccessibility.Map.Tools {
	/// <summary>What the map tools add to a tile's readout beyond their modes.</summary>
	internal static class TileExtras {
		public static void RegisterScreens() {
			_indicators = null;
			// Under fog, after the glade: a relic the game points at there (an order's target, a
			// perk that reveals one), by the name its marker shows.
			TileReadout.Add("maptools.highlightedRelic", TileReadout.Order.Glade + 50, HighlightedRelic, PieceVisibility.Hidden);
			// Before the core's handler, which opens what stands on the tile.
			SettlementMap.AddActivator(900, PickActor);
		}

		// Enter on a tile where nothing can be opened but somebody stands: what a click on a
		// villager or an automaton does (GameInputService.PickTarget: the object under the pointer
		// first, else the actor there), which opens the game's panel for them. A finished road or
		// field is a building nothing opens. When the game would ignore the click, the core's
		// handler says so.
		private static bool PickActor(TileInfo tile) {
			if (tile.Hidden) return false;
			var target = tile.Object;
			if (target != null && target.CanBePicked()) return false;
			var actor = ActorOn(tile.Position);
			if (actor == null || MB.InputService.IsLocked() || actor.ShouldIgnoreClick()) return false;
			if (GameMB.GameInputService is GameInputService input) input.Unpick();
			actor.Pick();
			return true;
		}

		private static Actor ActorOn(Vector2Int tile) {
			foreach (var villager in GameMB.VillagersService.Villagers.Values) {
				if (villager == null || villager.Destroyed || !villager.state.isAlive) continue;
				if (villager.Position.ToGrid() == tile) return villager;
			}
			if (GameMB.AutomatonsService is AutomatonsService automatons) {
				foreach (var automaton in automatons.Automatons.Values) {
					if (automaton == null || automaton.Destroyed) continue;
					if (automaton.Position.ToGrid() == tile) return automaton;
				}
			}
			return null;
		}

		// The game's markers over highlighted relics. Nothing in the game holds the controller, so
		// it is found once per settlement and kept; looked for at most once a frame while missing.
		private static RelicsIndicatorsController _indicators;
		private static int _lookedFrame = -1;

		private static RelicsIndicatorsController Indicators {
			get {
				if (_indicators == null && _lookedFrame != Time.frameCount) {
					_lookedFrame = Time.frameCount;
					_indicators = Object.FindObjectOfType<RelicsIndicatorsController>();
				}
				return _indicators;
			}
		}

		private static string HighlightedRelic(TileInfo tile) {
			var indicators = Indicators;
			if (indicators == null) return null;
			foreach (var relic in indicators.shown.Keys) {
				if (relic == null || relic.field != tile.Position) continue;
				var model = Eremite.MB.Settings.GetRelic(relic.name);
				if (model == null) continue;
				return Loc.T("maptools.relic.highlighted", new { name = model.displayName.Text });
			}
			return null;
		}
	}
}
