using System.Collections.Generic;
using Eremite.Model;
using Eremite.Model.State;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// A group of newcomers, from a <see cref="NewcomersGroup"/>: the villagers of each species
	/// and the goods they bring, as the game's NewcomersGroupSlot shows them with portraits and
	/// good slots. Each species and each good is a line of its own and a link.
	/// </summary>
	public sealed class NewcomersRenderer: DetailsRenderer<NewcomersGroup> {
		// "3 Humans, 2 Beavers": who is in the group.
		protected override string Name(NewcomersGroup group) {
			var names = new List<string>();
			foreach (var entry in Villagers(group))
				names.Add(GameData.Amount(entry.Value, entry.Key.GetDisplayNameFor(entry.Value)));
			return names.Count > 0 ? string.Join(", ", names) : null;
		}

		protected override void Render(NewcomersGroup group, DetailsDoc doc) {
			var villagers = Villagers(group);
			// A group of one species is its own title: its line would only repeat it.
			if (villagers.Count > 1)
				foreach (var entry in villagers)
					doc.Line(GameData.Amount(entry.Value, entry.Key.GetDisplayNameFor(entry.Value)), entry.Key);
			else if (villagers.Count == 1)
				doc.Link(villagers[0].Key);

			if (group.goods != null)
				foreach (Good good in group.goods)
					if (!good.IsNone()) doc.Link(good);
		}

		// The species of the group with their counts, in the game's own order.
		private static List<KeyValuePair<RaceModel, int>> Villagers(NewcomersGroup group) {
			var villagers = new List<KeyValuePair<RaceModel, int>>();
			var settings = GameData.Settings;
			if (group.races == null || settings == null) return villagers;
			foreach (var entry in group.races) {
				if (entry.Value <= 0 || !settings.ContainsRace(entry.Key)) continue;
				villagers.Add(new KeyValuePair<RaceModel, int>(settings.GetRace(entry.Key), entry.Value));
			}
			return villagers;
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	public static partial class DetailsDev {
		/// <summary>A newcomers group made up for testing: two species and two goods.</summary>
		public static NewcomersGroup Newcomers() {
			var group = new NewcomersGroup();
			var races = GameData.Settings.Races;
			group.Add(races[0], 3);
			if (races.Length > 1) group.Add(races[1], 1);
			group.goods.Add(new Good(GameData.Settings.Goods[0].Name, 10));
			group.goods.Add(new Good(GameData.Settings.Goods[1].Name, 5));
			return group;
		}
	}
}
#endif
