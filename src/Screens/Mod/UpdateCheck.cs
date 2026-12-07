using System;
using System.IO;
using System.Net;
using System.Threading;
using ATSAccessibility.Settings;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// Once per launch, asks GitHub for the mod's latest release and says whether the installer should
	/// be run. Nobody pressed a key for it, so the line queues. A failure is only logged.
	///
	/// A debug build never asks by itself, so test runs and reloads stay off the network. There,
	/// <see cref="Start"/> asks once for real and <see cref="Receive"/> plays an answer.
	/// </summary>
	internal static class UpdateCheck {
		private const string Url = "https://api.github.com/repos/rashadnaqeeb/ats-accessibility-mod/releases/latest";

		// The first screen's own speech goes first.
		private const float AnnounceDelay = 3f;

		private static BoolSetting _enabled;
		private static bool _started;
		private static float _readyAt;
		private static volatile string _latest; // the answer, until Tick has spoken it

		public static void RegisterSettings(CategorySetting into) {
			_enabled = new BoolSetting("check_updates", "mod.settings.check_updates", true, "mod.settings.check_updates");
			into.Add(_enabled);
		}

		/// <summary>Per frame: start the check when the first screen is up, then speak its result.</summary>
		public static void Tick() {
#if !DEBUG
			if (!_started && ScreenManager.Current != null) {
				if (_enabled != null && _enabled.Value) Start();
				else _started = true;
			}
#endif
			string latest = _latest;
			if (latest == null || UnityEngine.Time.unscaledTime < _readyAt) return;
			_latest = null;
			switch (ReleaseVersion.IsNewer(latest, Main.Version)) {
				case true: Tts.Speak(Loc.T("mod.update.available")); break;
				case false: Tts.Speak(Loc.T("mod.update.current")); break;
				default: Main.Log?.Warning("[update] cannot compare version " + latest + " with " + Main.Version); break;
			}
		}

		/// <summary>Ask GitHub, once per launch.</summary>
		public static void Start() {
			if (_started) return;
			_started = true;
			_readyAt = UnityEngine.Time.unscaledTime + AnnounceDelay;
			new Thread(Ask) { IsBackground = true }.Start();
		}

		private static void Ask() {
			try {
				var request = (HttpWebRequest)WebRequest.Create(Url);
				request.UserAgent = "ATSAccessibility"; // GitHub refuses a request without one
				request.Timeout = 10000;
				using (var response = request.GetResponse())
				using (var reader = new StreamReader(response.GetResponseStream()))
					Receive(reader.ReadToEnd());
			} catch (Exception e) {
				Main.Log?.Log("[update] check failed: " + e.Message);
			}
		}

		/// <summary>Take GitHub's answer.</summary>
		public static void Receive(string json) {
			string latest = ReleaseVersion.FromRelease(json);
			Main.Log?.Log("[update] latest release: " + (latest ?? "not in the answer"));
			_latest = latest;
		}

		public static void Reset() {
			_enabled = null;
			_latest = null;
		}
	}
}
