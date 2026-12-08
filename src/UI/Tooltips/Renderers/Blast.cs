using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Model;
using Eremite.Model.Effects;
using Eremite.Model.Effects.Events;
using UnityEngine;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// What a glade event's explosion would hit. The game draws the area on the map while the
	/// pointer is on the effect; the villagers and buildings inside it are what the explosion's own
	/// test finds (ExplosionExecutor).
	/// </summary>
	internal static class Blast {
		/// <summary>The line for an event that threatens to explode. Null for any other.</summary>
		public static string Of(Relic relic) {
			var explosion = Threat(relic);
			if (explosion == null) return null;
			var origin = new Vector2(relic.Center.x, relic.Center.z) - Constants.FieldCenter;
			var targets = new List<string>();
			if (explosion.killVillagers) {
				int count = 0;
				foreach (var villager in GameMB.VillagersService.Villagers.Values)
					if (Hits(origin, villager.Position.ToGrid(), Vector2Int.one, explosion.range)) count++;
				if (count > 0) targets.Add(Localization.Plurals.Text("tooltips.blast.villagers", count, new { count }));
			}
			if (explosion.destroyBuildings)
				foreach (var building in GameMB.BuildingsService.Buildings.Values)
					if (building != null && building != relic && !(building is Road) && Hits(origin, building.Field, building.Size, explosion.range))
						targets.Add(building.DisplayName);
			return targets.Count == 0 ? Loc.T("tooltips.blast.none") : Loc.T("tooltips.blast", new { targets = string.Join(", ", targets) });
		}

		public static void Write(Relic relic, DetailsDoc doc) {
			if (GameData.InSettlement) doc.Line(Of(relic));
		}

		// The first explosion among the event's threats, also inside an effect made of several.
		private static ExplosionEffectModel Threat(Relic relic) {
			var model = relic.model;
			if (!model.hasDynamicEffects) return In(model.activeEffects);
			if (model.effectsTiers != null)
				foreach (var tier in model.effectsTiers) {
					var found = In(tier?.effect);
					if (found != null) return found;
				}
			return null;
		}

		private static ExplosionEffectModel In(EffectModel[] effects) {
			if (effects == null) return null;
			foreach (var effect in effects) {
				if (effect is ExplosionEffectModel explosion) return explosion;
				if (effect is CompositeEffectModel composite) {
					var found = In(composite.rewards);
					if (found != null) return found;
				}
			}
			return null;
		}

		private static bool Hits(Vector2 origin, Vector2Int field, Vector2Int size, float range) {
			for (int x = field.x; x < field.x + size.x; x++)
				for (int y = field.y; y < field.y + size.y; y++)
					if (Vector2.Distance(origin, new Vector2(x, y)) < range) return true;
			return false;
		}
	}
}
