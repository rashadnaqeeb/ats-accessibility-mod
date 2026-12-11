using System;
using System.Collections.Generic;
using Loadstar;
using Loadstar.Audio;

namespace ATSAccessibility.Audio {
	/// <summary>
	/// The mod's own sounds (footsteps, the scanner's beep), and the game's sounds of the focus
	/// moving (FocusShow), through Loadstar's audio output: a
	/// native mixer on its own thread with the shortest period the system gives, where Unity's
	/// mixer adds tens of milliseconds between a key and its sound (in this game a buffer of 1024
	/// frames, four deep). One planar space, the listener at its middle, and every cue fired
	/// relative to it with a pan: nothing here is placed in the world.
	///
	/// Opened on first use. When Loadstar cannot open an output (the library missing, no device),
	/// that is logged once and <see cref="Available"/> stays false: the callers then play through
	/// Unity as before.
	///
	/// A cue with an id plays again in place when fired again (its last sound is cut, not
	/// stacked), and can be stopped. Buffers are uploaded once and kept until <see cref="Dispose"/>.
	/// </summary>
	internal static class Cues {
		private const float MasterGain = 0.5f;

		/// <summary>What a cue's gain is multiplied by to come out as loud as the same samples at the
		/// same volume through Unity: the output's master gain undone, and the centre of the pan,
		/// which puts each side at its square root of one half, made up. For the game's own sounds,
		/// whose volumes are set for Unity; the mod's own were set by ear.</summary>
		public const float AsUnity = 1f / (MasterGain * 0.70710678f);

		private static AudioDevice _device;
		private static uint _space, _bus;
		private static bool _tried;
		private static readonly Dictionary<string, uint?> _buffers = new Dictionary<string, uint?>();
		private static Finished[] _finished = new Finished[32];

		/// <summary>Whether cues play through Loadstar. Opens the output the first time.</summary>
		public static bool Available {
			get {
				if (!_tried) Open();
				return _device != null;
			}
		}

		private static void Open() {
			_tried = true;
			try {
				// Half: Loadstar plays past the game's own volume settings, and at full gain the cues
				// were far louder than through Unity. A footstep slider at 100 is now what 50 was.
				var device = AudioDevice.Open(new DeviceConfig { MasterGain = MasterGain });
				_space = device.CreateSpace(SpaceMode.Planar, 1f, 1f);
				device.SetListener(_space, new Vec3(0, 0, 0), new Vec3(0, 0, -1), new Vec3(0, 1, 0));
				// No distance model: every cue sits on the listener and carries its own gain.
				device.SetChain(ChainTarget.ForSpace(_space), new[] { EffectDesc.Distance(1f, 0f, 0f, DistanceModel.None) });
				_bus = device.CreateBus(_space);
				_device = device;
				Main.Log?.Log("[audio] Loadstar output: " + device.Info);
			} catch (DllNotFoundException e) {
				Main.Log?.Warning("[audio] loadstar.dll could not be loaded, sounds play through Unity: " + e.Message);
			} catch (EntryPointNotFoundException e) {
				Main.Log?.Warning("[audio] loadstar.dll has no audio output, sounds play through Unity: " + e.Message);
			} catch (Exception e) {
				Main.Log?.Warning("[audio] Loadstar output did not open, sounds play through Unity: " + e.Message);
			}
		}

		/// <summary>The cues' ids: firing one again cuts its last sound.</summary>
		public const ulong Footstep = 1, FootstepLayer = 2, ScannerBeep = 3, Interface = 4;

		/// <summary>The buffer for <paramref name="key"/>, made by <paramref name="make"/> the first
		/// time: interleaved samples, their channels and rate. Null when there is nothing to play (a
		/// maker that fails logs why and returns no samples). Loadstar numbers buffers from 0.</summary>
		public static uint? Buffer(string key, Func<(float[] samples, int channels, int rate)> make) {
			if (_device == null) return null;
			if (_buffers.TryGetValue(key, out uint? buffer)) return buffer;
			var (samples, channels, rate) = make();
			buffer = samples == null || samples.Length == 0 ? (uint?)null : _device.CreateBuffer(samples, (uint)channels, (uint)rate);
			_buffers[key] = buffer;
			return buffer;
		}

		/// <summary>Play a buffer now. <paramref name="pitch"/> is the playback rate (1 as recorded),
		/// <paramref name="pan"/> -1 left to 1 right. A nonzero <paramref name="id"/> cuts that id's
		/// last sound.</summary>
		public static void Fire(ulong id, uint? buffer, float gain, float pitch, float pan) {
			if (_device == null || buffer == null) return;
			var desc = SourceDesc.Buffer_(id, buffer.Value, Bounds.Point(new Vec3(0, 0, 0)))
				.Relative(Math.Max(-1f, Math.Min(1f, pan))).OnBus(_bus).WithGain(Math.Max(0f, gain));
			desc.Pitch = pitch;
			_device.Fire(_space, desc);
		}

		/// <summary>Stop the sound fired with this id, if it still plays.</summary>
		public static void Stop(ulong id) {
			if (_device == null) return;
			try {
				_device.Stop(_space, id);
			} catch (LoadstarException) {
				// Already finished and gone.
			}
		}

		/// <summary>Per frame: take the finished cues the output reports, so its list never fills.</summary>
		public static void Tick() {
			if (_device == null) return;
			_device.TakeFinished(ref _finished);
		}

		public static void Dispose() {
			var device = _device;
			_device = null;
			_tried = false;
			_buffers.Clear();
			device?.Dispose(); // closing the output frees its buffers
		}
	}
}
