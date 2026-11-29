using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace ATSAccessibility.Utils {
	public static class UpdateChecker {
		private static readonly string API_URL = "https://api.github.com/repos/rashadnaqeeb/ats-accessibility-mod/releases/latest";
		private static readonly Regex TagRegex = new Regex(@"""tag_name""\s*:\s*""v?([^""]+)""", RegexOptions.Compiled);

		private static volatile string _result; // null = pending, "up-to-date", "update-available", or "error:..."
		private static bool _checked = false;

		public static void Check(string currentVersion) {
			if (_checked) return;
			_checked = true;
			_result = null;

			UnityEngine.Debug.Log($"[ATSAccessibility] Update check starting (current version: {currentVersion})");

			var thread = new Thread(() => {
				try {
					var request = (HttpWebRequest)WebRequest.Create(API_URL);
					request.UserAgent = "ATSAccessibility";
					request.Timeout = 10000;

					using (var response = (HttpWebResponse)request.GetResponse())
					using (var reader = new StreamReader(response.GetResponseStream())) {
						string json = reader.ReadToEnd();
						var match = TagRegex.Match(json);
						if (match.Success) {
							string latestVersion = match.Groups[1].Value;
							UnityEngine.Debug.Log($"[ATSAccessibility] Latest release version: {latestVersion}");
							int cmp;
							if (!TryCompareVersions(latestVersion, currentVersion, out cmp))
								_result = $"error:Could not compare versions {latestVersion} and {currentVersion}";
							else if (cmp > 0)
								_result = "update-available";
							else
								_result = "up-to-date";
						} else {
							_result = "error:Could not parse release version";
						}
					}
				} catch (Exception ex) {
					_result = $"error:{ex.Message}";
				}
			});
			thread.IsBackground = true;
			thread.Start();
		}

		/// <summary>
		/// Compares dotted numeric versions ("1.7" vs "1.7.1"), treating missing
		/// components as 0 and ignoring any pre-release/build suffix after '-' or '+'.
		/// Sets <paramref name="result"/> to a positive number when <paramref name="a"/> is
		/// strictly newer than <paramref name="b"/>, so a dev build ahead of the latest
		/// release is not told to update. Returns false if either version is unparseable.
		/// </summary>
		private static bool TryCompareVersions(string a, string b, out int result) {
			result = 0;
			if (!TryParseVersion(a, out var pa) || !TryParseVersion(b, out var pb)) return false;
			int len = Math.Max(pa.Length, pb.Length);
			for (int i = 0; i < len; i++) {
				int x = i < pa.Length ? pa[i] : 0;
				int y = i < pb.Length ? pb[i] : 0;
				if (x != y) {
					result = x.CompareTo(y);
					return true;
				}
			}
			return true;
		}

		private static bool TryParseVersion(string version, out int[] parts) {
			parts = null;
			if (string.IsNullOrEmpty(version)) return false;
			string core = version.Trim().TrimStart('v', 'V');
			int cut = core.IndexOfAny(new[] { '-', '+' });
			if (cut >= 0) core = core.Substring(0, cut);
			string[] pieces = core.Split('.');
			parts = new int[pieces.Length];
			for (int i = 0; i < pieces.Length; i++) {
				if (!int.TryParse(pieces[i], NumberStyles.None, CultureInfo.InvariantCulture, out parts[i])) {
					parts = null;
					return false;
				}
			}
			return true;
		}

		/// <summary>
		/// Call from Update(). Returns true once the check has been handled (no further polling needed).
		/// </summary>
		public static bool TryAnnounceResult() {
			if (_result == null) return false;

			if (_result == "up-to-date") {
				Speech.Say(Strings.Get("util.update_checker.up_to_date"), interrupt: false);
			} else if (_result == "update-available") {
				Speech.Say(Strings.Get("util.update_checker.update_available"), interrupt: false);
			} else {
				// error - log but don't bother the user
				UnityEngine.Debug.Log($"[ATSAccessibility] Update check failed: {_result}");
			}

			return true;
		}

		/// <summary>
		/// Reset state for next session (called on scene unload if needed).
		/// </summary>
		public static void Reset() {
			_checked = false;
			_result = null;
		}
	}
}
