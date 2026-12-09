using System;
using UnityEngine;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// The scanner's direction beep: one short tone per landing. The pan says how far left or right
	/// the entry is, the pitch how far up or down, the volume how far away
	/// (<see cref="ScanBeepMath"/>). Off unless the setting is on.
	///
	/// The tone is made here, in code: 75 ms of 700 Hz with two harmonics and 5 ms fades, the Civ V
	/// mod's beep. It plays on an audio source of the mod's own, so nothing of the game's is
	/// touched. The source and the clip are destroyed in <see cref="Dispose"/>.
	/// </summary>
	internal static class ScanBeep {
		private const string ObjectName = "ATSAccessibility.ScannerBeep";
		private const int SampleRate = 44100;

		private static GameObject _object;
		private static AudioSource _source;
		private static AudioClip _clip;

#if DEBUG
		/// <summary>The values last played, for the dev server (the tester cannot hear).</summary>
		public static string LastPlayed { get; private set; }
#endif

		public static void Play(float pan, float pitch, float volume) {
			try {
#if DEBUG
				LastPlayed = "pan " + pan.ToString("F2") + " pitch " + pitch.ToString("F3") + " volume " + volume.ToString("F2");
#endif
				// Through Loadstar when it has an output: Unity's mixer is late by tens of milliseconds.
				if (ATSAccessibility.Audio.Cues.Available) {
					uint? buffer = ATSAccessibility.Audio.Cues.Buffer("scanner/beep", () => (ToneSamples(), 1, SampleRate));
					ATSAccessibility.Audio.Cues.Fire(ATSAccessibility.Audio.Cues.ScannerBeep, buffer, volume, pitch, pan);
					return;
				}
				if (_source == null) Create();
				_source.panStereo = pan;
				_source.pitch = pitch;
				_source.volume = volume;
				_source.Stop();
				_source.Play();
			} catch (Exception e) {
				Main.Log?.Error("[scanner] beep: " + e.Message);
			}
		}

		private static void Create() {
			// A copy left behind by a module that was not disposed cleanly.
			var stale = GameObject.Find(ObjectName);
			if (stale != null) UnityEngine.Object.Destroy(stale);

			_clip = MakeTone();
			_object = new GameObject(ObjectName);
			UnityEngine.Object.DontDestroyOnLoad(_object);
			_source = _object.AddComponent<AudioSource>();
			_source.clip = _clip;
			_source.playOnAwake = false;
			_source.loop = false;
			_source.spatialBlend = 0f;          // plain stereo: the pan is ours
			_source.ignoreListenerPause = true; // also heard while the game is paused
			_source.bypassEffects = true;
			_source.bypassReverbZones = true;
		}

		private static AudioClip MakeTone() {
			var samples = ToneSamples();
			var clip = AudioClip.Create(ObjectName, samples.Length, 1, SampleRate, false);
			clip.SetData(samples, 0);
			return clip;
		}

		private static float[] ToneSamples() {
			const float seconds = 0.075f, fade = 0.005f, frequency = 700f, peak = 0.5f;
			int count = (int)(SampleRate * seconds);
			int fadeCount = (int)(SampleRate * fade);
			var samples = new float[count];
			for (int i = 0; i < count; i++) {
				float t = (float)i / SampleRate;
				float wave = Mathf.Sin(2 * Mathf.PI * frequency * t)
					+ 0.55f * Mathf.Sin(2 * Mathf.PI * frequency * 2 * t)
					+ 0.18f * Mathf.Sin(2 * Mathf.PI * frequency * 3 * t);
				float envelope = 1f;
				if (i < fadeCount) envelope = (float)i / fadeCount;
				else if (i >= count - fadeCount) envelope = (float)(count - 1 - i) / fadeCount;
				samples[i] = wave / 1.73f * peak * envelope;
			}
			return samples;
		}

		public static void Dispose() {
			if (_object != null) UnityEngine.Object.Destroy(_object);
			if (_clip != null) UnityEngine.Object.Destroy(_clip);
			_object = null;
			_source = null;
			_clip = null;
#if DEBUG
			LastPlayed = null;
#endif
		}
	}
}
