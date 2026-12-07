using Eremite;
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
