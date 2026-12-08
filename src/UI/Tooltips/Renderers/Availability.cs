using System.Text.RegularExpressions;
using Eremite;
using Eremite.Buildings;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// What the game says with a colour in the descriptions of goods and needs, in words. In a
	/// settlement a building the player has the blueprint of is blue, one that stands without a
	/// blueprint is orange, any other is plain; a species living here is blue (GoodModel and
	/// GoodPresentationModel).
	/// </summary>
	internal static class Availability {
		private static readonly Regex Coloured = new Regex("<color=(#1EC4EC|#EC931E)>(.*?)</color>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

		/// <summary>The description with the colours written out.</summary>
		public static string Say(string description) {
			if (string.IsNullOrEmpty(description) || !GameData.InSettlement) return description;
			return Coloured.Replace(description, match => {
				string name = match.Groups[2].Value;
				if (match.Groups[1].Value.ToUpperInvariant() == "#EC931E") return Standing(name);
				return IsSpecies(TextUtil.StripRichText(name))
					? Loc.T("tooltips.available.here", new { name })
					: Loc.T("tooltips.available.blueprint", new { name });
			});
		}

		/// <summary>A building's name with the same mark.</summary>
		public static string Name(BuildingModel building) {
			string name = building.displayName.Text;
			if (!GameData.InSettlement) return name;
			if (GameMB.GameContentService.IsUnlocked(building)) return Loc.T("tooltips.available.blueprint", new { name });
			return GameMB.BuildingsService.HasAny(building) ? Standing(name) : name;
		}

		private static string Standing(string name) => Loc.T("tooltips.available.standing", new { name });

		private static bool IsSpecies(string name) {
			foreach (var race in GameData.Settings.Races)
				if (race != null && race.pluralName.Text == name) return true;
			return false;
		}
	}
}
