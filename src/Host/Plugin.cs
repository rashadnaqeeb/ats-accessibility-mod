using System;
using System.IO;
using System.Runtime.InteropServices;
using ATSAccessibility.Modularity;
using BepInEx;
using UnityEngine;

namespace ATSAccessibility {
	/// <summary>
	/// What the module sees of the host. These statics outlive every module reload.
	/// </summary>
	public static class Main {
		public const string Guid = "com.accessibility.ats";
		public const string Name = "ATS Accessibility";
		public const string Version = "2.0.0";

		public static ModLogger Log;

		/// <summary>Master switch. The module's Tick observes it.</summary>
		public static bool Enabled = true;

		/// <summary>The plugin folder: BepInEx/plugins/ATSAccessibility. Assets, natives and the
		/// module live under it.</summary>
		public static string ModDir { get; private set; }

#if DEBUG
		/// <summary>Dev only. While true the speech layer sends nothing to a screen reader or voice;
		/// the dev server's speech tap still records every line. Set from the first frame by the
		/// marker file <c>dev-mute</c> in the plugin folder, and by POST /mute.</summary>
		public static bool SpeechMuted;

		/// <summary>Dev only. While true the host holds Unity's master volume at zero.</summary>
		public static bool AudioMuted;

		/// <summary>Dev only. When above zero the host holds the game at this frame rate, with
		/// vsync off: a test rig running in the background should not take the owner's GPU.
		/// Set by the marker file <c>dev-fps</c> (a number) in the plugin folder.</summary>
		public static int DevFrameCap;
#endif

		internal static void Init(string modDir, ModLogger log) {
			ModDir = modDir;
			Log = log;
		}
	}

	/// <summary>
	/// The permanent host: the BepInEx entry. It owns only what can never hot-reload: this entry,
	/// the per-frame <see cref="Ticker"/>, the dev server socket and the <see cref="ModuleLoader"/>.
	/// Every feature lives in the byte-loaded module (module/ATSAccessibility.Module.dll under the
	/// plugin folder), which swaps with POST /reload. Changing host code needs a game restart.
	/// </summary>
	[BepInPlugin(Main.Guid, Main.Name, Main.Version)]
	public sealed class Plugin: BaseUnityPlugin {
		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern bool SetDllDirectory(string lpPathName);

		private void Awake() {
			var log = new ModLogger(Logger);
			string modDir = Path.GetDirectoryName(Info.Location);
			Main.Init(modDir, log);

			try {
				// The native speech libraries sit in the plugin folder. Put it on the DLL search
				// path before anything P/Invokes them.
				if (!SetDllDirectory(modDir))
					log.Warning("SetDllDirectory failed: " + Marshal.GetLastWin32Error());

#if DEBUG
				// Read before anything can speak or play: a test rig must be silent from the first frame.
				if (File.Exists(Path.Combine(modDir, Dev.DevServer.MuteMarker))) {
					Main.SpeechMuted = true;
					Main.AudioMuted = true;
					AudioListener.volume = 0f;
					log.Log("dev-mute marker found: speech and game audio muted");
				}
				string fpsMarker = Path.Combine(modDir, Dev.DevServer.FpsMarker);
				if (File.Exists(fpsMarker) && int.TryParse(File.ReadAllText(fpsMarker).Trim(), out int cap) && cap > 0) {
					Main.DevFrameCap = cap;
					log.Log("dev-fps marker found: frame rate capped at " + cap);
				}
#endif

				// BepInEx's own manager object can be destroyed by a game; drive the frame loop from
				// an object of our own that survives scene loads.
				var ticker = new GameObject("ATSAccessibility.Ticker");
				ticker.hideFlags = HideFlags.HideAndDontSave;
				DontDestroyOnLoad(ticker);
				ticker.AddComponent<Ticker>();

#if DEBUG
				Dev.DevServer.Instance.Start();
#endif

				ModuleLoader.LoadInitial(Path.Combine(modDir, "module", "ATSAccessibility.Module.dll"));
				log.Log(Main.Name + " " + Main.Version + " host initialized.");
			} catch (Exception e) {
				log.Error("Host initialization failed: " + e);
			}
		}

		/// <summary>The per-frame driver. The negative execution order runs it before the game's
		/// scripts each frame, so a key the mod consumes is consumed before the game looks.</summary>
		[DefaultExecutionOrder(-10000)]
		private sealed class Ticker: MonoBehaviour {
#if DEBUG
			private float _volumeBeforeMute = -1f;
#endif

			private void Update() {
#if DEBUG
				if (Main.AudioMuted) {
					if (_volumeBeforeMute < 0f) _volumeBeforeMute = AudioListener.volume > 0f ? AudioListener.volume : 1f;
					AudioListener.volume = 0f;
				} else if (_volumeBeforeMute >= 0f) {
					AudioListener.volume = _volumeBeforeMute;
					_volumeBeforeMute = -1f;
				}
				if (Main.DevFrameCap > 0 && (Application.targetFrameRate != Main.DevFrameCap || QualitySettings.vSyncCount != 0)) {
					QualitySettings.vSyncCount = 0;
					Application.targetFrameRate = Main.DevFrameCap;
				}
				// Dev jobs run even when the mod is switched off, so the driver stays usable.
				try { Dev.DevServer.Instance.Pump(); } catch (Exception e) { Main.Log?.Error("[pump] " + e); }
#endif
				ModuleLoader.Tick();
			}
		}
	}
}
