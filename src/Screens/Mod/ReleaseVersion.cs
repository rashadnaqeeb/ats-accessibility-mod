using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>Reading and comparing the mod's version numbers. Base class library only: the tests
	/// compile this file.</summary>
	internal static class ReleaseVersion {
		private static readonly Regex Tag = new Regex(@"""tag_name""\s*:\s*""v?([^""]+)""", RegexOptions.IgnoreCase);

		/// <summary>The version in GitHub's answer about the latest release, or null.</summary>
		public static string FromRelease(string json) {
			var match = Tag.Match(json ?? "");
			return match.Success ? match.Groups[1].Value : null;
		}

		/// <summary>Whether <paramref name="latest"/> is newer than <paramref name="current"/>: "1.7.1"
		/// is newer than "1.7". What follows a '-' or '+' is ignored. Null when either is no version.</summary>
		public static bool? IsNewer(string latest, string current) {
			if (!TryParse(latest, out var a) || !TryParse(current, out var b)) return null;
			for (int i = 0; i < Math.Max(a.Length, b.Length); i++) {
				int x = i < a.Length ? a[i] : 0;
				int y = i < b.Length ? b[i] : 0;
				if (x != y) return x > y;
			}
			return false;
		}

		private static bool TryParse(string version, out int[] parts) {
			parts = null;
			if (string.IsNullOrEmpty(version)) return false;
			string core = version.Trim().TrimStart('v', 'V');
			int cut = core.IndexOfAny(new[] { '-', '+' });
			if (cut >= 0) core = core.Substring(0, cut);
			var pieces = core.Split('.');
			var numbers = new int[pieces.Length];
			for (int i = 0; i < pieces.Length; i++)
				if (!int.TryParse(pieces[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i])) return false;
			parts = numbers;
			return true;
		}
	}
}
