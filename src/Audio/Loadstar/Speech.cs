// Vendored from WOTR's copy of Loadstar.Net (external/loadstar/bindings/csharp/Loadstar.Net/Speech.cs,
// MIT). Kept in the module so the byte-loaded assembly carries its own P/Invoke surface. Trimmed to
// flat speech: rendering and positional speech (lv_render*, lv_speak_at) are not bound, because this
// mod has no audio mixer to place speech in. Update by re-copying when Loadstar's ABI changes.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Loadstar.Speech {
	// Mirrors the lv_* surface in include/loadstar.h (docs/speech-spec.md). Text crosses as UTF-8:
	// inbound strings are marshalled NUL-terminated by the runtime; outbound strings use the
	// two-call buffer pattern wrapped in ReadString.

	/// <summary>Leaf feature bits (<c>lv_voice_features</c>).</summary>
	[Flags]
	public enum SpeechFeature: ulong {
		None = 0,
		Speak = 1UL << 0,
		/// <summary>Speech plus braille where the reader supports both.</summary>
		Output = 1UL << 1,
		Braille = 1UL << 2,
		Stop = 1UL << 3,
		Pause = 1UL << 4,
		/// <summary>The backend can say whether an utterance is still being spoken.</summary>
		IsSpeaking = 1UL << 5,
		SetRate = 1UL << 6,
		SetPitch = 1UL << 7,
		SetVolume = 1UL << 8,
		/// <summary>Speak to memory (render, positional speech).</summary>
		Render = 1UL << 9,
		Ssml = 1UL << 10,
		/// <summary>More than one utterance may be in flight at once on this voice.</summary>
		MultiInstance = 1UL << 11,
		/// <summary>The output is the user's screen reader, not a synthesizer.</summary>
		ScreenReader = 1UL << 12,
	}

	[Flags]
	public enum ProfileFlags: uint {
		None = 0,
		/// <summary>Fail with <see cref="Status.VoiceUnavailable"/> rather than walk up the tree.</summary>
		NoFallback = 1,
		/// <summary>Trim leading and trailing silence from rendered speech.</summary>
		TrimSilence = 2,
	}

	[Flags]
	public enum SpeakFlags: uint {
		None = 0,
		/// <summary>Stop what this queue is speaking, drop what it has pending, then speak this.</summary>
		Interrupt = 1,
		/// <summary>Go to the head of the queue without cutting anything.</summary>
		Front = 2,
		/// <summary>The text is SSML.</summary>
		Ssml = 4,
		/// <summary>Speech plus braille where the voice supports it.</summary>
		BrailleToo = 8,
	}

	public enum UtteranceState: uint {
		Pending = 0,
		Speaking = 1,
		Done = 2,
		Cancelled = 3,
		/// <summary>Not issued by this context, or older than the state table remembers.</summary>
		Unknown = 4,
	}

	/// <summary>Mirrors <c>LsSpeechProfile</c> (24 bytes): flat, caller-owned, passed with every call.
	/// <see cref="Voice"/> 0 is the root auto: the running screen reader, else the default synthesizer voice.</summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct Profile {
		public ulong Voice;
		/// <summary>0 to 1; 0.5 is the voice's default.</summary>
		public float Rate;
		public float Pitch;
		/// <summary>0 to 1.</summary>
		public float Volume;
		public ProfileFlags Flags;

		public static Profile Default => new Profile { Voice = 0, Rate = 0.5f, Pitch = 0.5f, Volume = 1f };
		public static Profile For(ulong voice) { var p = Default; p.Voice = voice; return p; }
	}

	/// <summary>Mirrors <c>LsSpeechQueueOptions</c>.</summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct QueueOptions {
		/// <summary>1 is sequential; 0 is unlimited overlap (synthesizer voices only; a screen reader is one channel).</summary>
		public uint MaxConcurrent;
		public uint GapMs;

		public static QueueOptions Sequential(uint gapMs = 0) => new QueueOptions { MaxConcurrent = 1, GapMs = gapMs };
		public static QueueOptions Unlimited => new QueueOptions { MaxConcurrent = 0, GapMs = 0 };
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct NativeSpeechConfig {
		public IntPtr PrismPath;
		public uint LoadPrism;
		public uint UtteranceHistory;
	}

	/// <summary>A category of the voice tree: a fixed key the mod localizes, a default English name, a rank.</summary>
	public sealed class SpeechCategory {
		public ulong Id { get; internal set; }
		public string Key { get; internal set; } = "";
		public string Name { get; internal set; } = "";
		public int Rank { get; internal set; }
		/// <summary>The voice id meaning "this category's best".</summary>
		public ulong Auto { get; internal set; }
		public List<SpeechVoice> Voices { get; } = new List<SpeechVoice>();
	}

	/// <summary>A leaf of the voice tree: a screen reader or an installed synthesizer voice.</summary>
	public sealed class SpeechVoice {
		public ulong Id { get; internal set; }
		public string Name { get; internal set; } = "";
		/// <summary>BCP-47 where known, else empty.</summary>
		public string Language { get; internal set; } = "";
		public ulong Category { get; internal set; }
		public SpeechFeature Features { get; internal set; }
		public bool Available { get; internal set; }
		public bool Has(SpeechFeature f) => (Features & f) == f;
	}

	/// <summary>Owns an <c>LvContext*</c>; releasing it calls <c>lv_destroy</c>.</summary>
	public sealed class SpeechHandle: SafeHandleZeroOrMinusOneIsInvalid {
		public SpeechHandle() : base(ownsHandle: true) { }
		protected override bool ReleaseHandle() { NativeSpeech.lv_destroy(handle); return true; }
	}

	internal static class NativeSpeech {
		private const string Lib = "loadstar";
		private const CallingConvention Cc = CallingConvention.Cdecl;
		// UnmanagedType.LPUTF8Str (48) is absent from older reference assemblies but marshalled by every
		// runtime this targets (.NET Framework 4.7+, Mono 5+): a NUL-terminated UTF-8 copy per call.
		private const UnmanagedType Utf8 = (UnmanagedType)48;

		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_create(in NativeSpeechConfig cfg, out SpeechHandle ctx);
		[DllImport(Lib, CallingConvention = Cc)] public static extern void lv_destroy(IntPtr ctx);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_prism_version(SpeechHandle ctx, [Out] byte[] buf, UIntPtr cap, out UIntPtr written);

		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_tree_refresh(SpeechHandle ctx, [MarshalAs(UnmanagedType.U1)] out bool changed);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_tree_generation(SpeechHandle ctx, out ulong generation);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_category_count(SpeechHandle ctx, out UIntPtr count);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_category_at(SpeechHandle ctx, UIntPtr index, out ulong id);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_category_key(SpeechHandle ctx, ulong id, [Out] byte[] buf, UIntPtr cap, out UIntPtr written);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_category_name(SpeechHandle ctx, ulong id, [Out] byte[] buf, UIntPtr cap, out UIntPtr written);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_category_rank(SpeechHandle ctx, ulong id, out int rank);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_category_auto(SpeechHandle ctx, ulong id, out ulong voice);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_voice_count(SpeechHandle ctx, ulong category, out UIntPtr count);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_voice_at(SpeechHandle ctx, ulong category, UIntPtr index, out ulong id);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_voice_name(SpeechHandle ctx, ulong id, [Out] byte[] buf, UIntPtr cap, out UIntPtr written);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_voice_language(SpeechHandle ctx, ulong id, [Out] byte[] buf, UIntPtr cap, out UIntPtr written);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_voice_category(SpeechHandle ctx, ulong id, out ulong category);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_voice_features(SpeechHandle ctx, ulong id, out ulong bits);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_voice_available(SpeechHandle ctx, ulong id, [MarshalAs(UnmanagedType.U1)] out bool available);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_resolve(SpeechHandle ctx, in Profile profile, ulong required, out ulong voice, [MarshalAs(UnmanagedType.U1)] out bool fellBack, out ulong missing);

		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_queue_create(SpeechHandle ctx, in QueueOptions options, out uint queue);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_queue_set(SpeechHandle ctx, uint queue, in QueueOptions options);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_queue_destroy(SpeechHandle ctx, uint queue);

		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_speak(SpeechHandle ctx, uint queue, in Profile profile, [MarshalAs(Utf8)] string text, uint flags, out ulong utterance);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_braille(SpeechHandle ctx, uint queue, in Profile profile, [MarshalAs(Utf8)] string text, out ulong utterance);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_gap(SpeechHandle ctx, uint queue, uint ms, out ulong utterance);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_stop(SpeechHandle ctx, uint queue);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_flush(SpeechHandle ctx, uint queue);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_pause(SpeechHandle ctx, uint queue);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_resume(SpeechHandle ctx, uint queue);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_cancel(SpeechHandle ctx, ulong utterance);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_stop_all(SpeechHandle ctx);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_utterance_state(SpeechHandle ctx, ulong utterance, out uint state);
		[DllImport(Lib, CallingConvention = Cc)] public static extern Status lv_utterance_voice(SpeechHandle ctx, ulong utterance, out ulong voice);
	}

	/// <summary>
	/// A speech context (speech spec sections 2 to 7): the voice tree, queues and utterances. Speaking
	/// verbs return a <see cref="Status"/> rather than throwing, since a refused utterance is an
	/// ordinary runtime outcome on a per-frame path.
	/// </summary>
	public sealed class SpeechContext: IDisposable {
		private readonly SpeechHandle _h;

		private SpeechContext(SpeechHandle h) => _h = h;

		/// <summary>Open a context. Cheap: backends probe on the library's worker, and the first
		/// utterance resolves once they have (see <see cref="Generation"/>).</summary>
		public static SpeechContext Open(string prismPath = null, bool loadPrism = true, uint utteranceHistory = 0) {
			var path = IntPtr.Zero;
			try {
				if (prismPath != null) {
					var bytes = Encoding.UTF8.GetBytes(prismPath + "\0");
					path = Marshal.AllocHGlobal(bytes.Length);
					Marshal.Copy(bytes, 0, path, bytes.Length);
				}
				var cfg = new NativeSpeechConfig { PrismPath = path, LoadPrism = loadPrism ? 1u : 0u, UtteranceHistory = utteranceHistory };
				NativeSpeech.lv_create(cfg, out var h).ThrowIfError(nameof(NativeSpeech.lv_create));
				return new SpeechContext(h);
			} finally {
				if (path != IntPtr.Zero) Marshal.FreeHGlobal(path);
			}
		}

		/// <summary>The Prism tag this library was validated against and where prism.dll was loaded from; empty if not loaded.</summary>
		public string PrismVersion => ReadString((byte[] buf, UIntPtr cap, out UIntPtr n) => NativeSpeech.lv_prism_version(_h, buf, cap, out n));

		/// <summary>Snapshot generation; 0 until the first probe has published.</summary>
		public ulong Generation {
			get { NativeSpeech.lv_tree_generation(_h, out var g).ThrowIfError(nameof(NativeSpeech.lv_tree_generation)); return g; }
		}

		/// <summary>Ask for a re-probe; returns whether the tree changed shape since the last call.
		/// The re-probe itself lands asynchronously.</summary>
		public bool Refresh() {
			NativeSpeech.lv_tree_refresh(_h, out var changed).ThrowIfError(nameof(NativeSpeech.lv_tree_refresh));
			return changed;
		}

		/// <summary>The whole tree, categories in rank order with their voices.</summary>
		public List<SpeechCategory> GetTree() {
			var result = new List<SpeechCategory>();
			NativeSpeech.lv_category_count(_h, out var count).ThrowIfError(nameof(NativeSpeech.lv_category_count));
			for (ulong i = 0; i < (ulong)count; i++) {
				NativeSpeech.lv_category_at(_h, (UIntPtr)i, out var id).ThrowIfError(nameof(NativeSpeech.lv_category_at));
				var cat = new SpeechCategory { Id = id };
				cat.Key = ReadString((byte[] buf, UIntPtr cap, out UIntPtr n) => NativeSpeech.lv_category_key(_h, id, buf, cap, out n));
				cat.Name = ReadString((byte[] buf, UIntPtr cap, out UIntPtr n) => NativeSpeech.lv_category_name(_h, id, buf, cap, out n));
				NativeSpeech.lv_category_rank(_h, id, out var rank).ThrowIfError(nameof(NativeSpeech.lv_category_rank));
				cat.Rank = rank;
				NativeSpeech.lv_category_auto(_h, id, out var auto).ThrowIfError(nameof(NativeSpeech.lv_category_auto));
				cat.Auto = auto;
				NativeSpeech.lv_voice_count(_h, id, out var vc).ThrowIfError(nameof(NativeSpeech.lv_voice_count));
				for (ulong j = 0; j < (ulong)vc; j++) {
					NativeSpeech.lv_voice_at(_h, id, (UIntPtr)j, out var vid).ThrowIfError(nameof(NativeSpeech.lv_voice_at));
					var voice = GetVoice(vid);
					if (voice != null) cat.Voices.Add(voice);
				}
				result.Add(cat);
			}
			return result;
		}

		/// <summary>One voice by id, or null if the tree has no such leaf right now.</summary>
		public SpeechVoice GetVoice(ulong id) {
			if (NativeSpeech.lv_voice_category(_h, id, out var cat) != Status.Ok) return null;
			var v = new SpeechVoice { Id = id, Category = cat };
			v.Name = ReadString((byte[] buf, UIntPtr cap, out UIntPtr n) => NativeSpeech.lv_voice_name(_h, id, buf, cap, out n));
			v.Language = ReadString((byte[] buf, UIntPtr cap, out UIntPtr n) => NativeSpeech.lv_voice_language(_h, id, buf, cap, out n));
			NativeSpeech.lv_voice_features(_h, id, out var bits);
			v.Features = (SpeechFeature)bits;
			NativeSpeech.lv_voice_available(_h, id, out var avail);
			v.Available = avail;
			return v;
		}

		/// <summary>What <paramref name="profile"/> would use right now for a call needing <paramref name="required"/>:
		/// <see cref="Status.Ok"/>, <see cref="Status.VoiceUnavailable"/> (voice 0) or <see cref="Status.NotSupported"/>
		/// (see <paramref name="missing"/>). Before the first probe, Ok with voice 0.</summary>
		public Status Resolve(in Profile profile, SpeechFeature required, out ulong voice, out bool fellBack, out SpeechFeature missing) {
			var st = NativeSpeech.lv_resolve(_h, profile, (ulong)required, out voice, out fellBack, out var m);
			missing = (SpeechFeature)m;
			return st;
		}

		public uint CreateQueue(QueueOptions options) {
			NativeSpeech.lv_queue_create(_h, options, out var q).ThrowIfError(nameof(NativeSpeech.lv_queue_create));
			return q;
		}

		public void SetQueue(uint queue, QueueOptions options) => NativeSpeech.lv_queue_set(_h, queue, options).ThrowIfError(nameof(NativeSpeech.lv_queue_set));
		public void DestroyQueue(uint queue) => NativeSpeech.lv_queue_destroy(_h, queue).ThrowIfError(nameof(NativeSpeech.lv_queue_destroy));

		/// <summary>Speak on <paramref name="queue"/>. Empty text is an already-done utterance.</summary>
		public Status Speak(uint queue, in Profile profile, string text, SpeakFlags flags, out ulong utterance)
			=> NativeSpeech.lv_speak(_h, queue, profile, text ?? "", (uint)flags, out utterance);

		/// <summary>Speech plus braille where the voice supports both.</summary>
		public Status Output(uint queue, in Profile profile, string text, SpeakFlags flags, out ulong utterance)
			=> Speak(queue, profile, text, flags | SpeakFlags.BrailleToo, out utterance);

		public Status Braille(uint queue, in Profile profile, string text, out ulong utterance)
			=> NativeSpeech.lv_braille(_h, queue, profile, text ?? "", out utterance);

		/// <summary>Silence as a queue item.</summary>
		public Status Gap(uint queue, uint ms, out ulong utterance) => NativeSpeech.lv_gap(_h, queue, ms, out utterance);

		/// <summary>Cut what this queue is speaking; keep what is pending.</summary>
		public void Stop(uint queue) => NativeSpeech.lv_stop(_h, queue);
		/// <summary>Drop everything pending on this queue; keep what is speaking.</summary>
		public void Flush(uint queue) => NativeSpeech.lv_flush(_h, queue);
		public void Pause(uint queue) => NativeSpeech.lv_pause(_h, queue);
		public void Resume(uint queue) => NativeSpeech.lv_resume(_h, queue);
		public void Cancel(ulong utterance) => NativeSpeech.lv_cancel(_h, utterance);
		public void StopAll() => NativeSpeech.lv_stop_all(_h);

		public UtteranceState State(ulong utterance) {
			NativeSpeech.lv_utterance_state(_h, utterance, out var raw);
			// Bit 0x10 marks a positional utterance spoken flat; this binding has no positional speech.
			return (UtteranceState)(raw & ~0x10u);
		}

		/// <summary>The voice that spoke (or will speak) the utterance after any fallback; 0 if not yet known.</summary>
		public ulong UtteranceVoice(ulong utterance) {
			NativeSpeech.lv_utterance_voice(_h, utterance, out var v);
			return v;
		}

		/// <summary>Close the context: stops every queue and joins the library's worker.</summary>
		public void Dispose() => _h.Dispose();

		private delegate Status StringCall(byte[] buf, UIntPtr cap, out UIntPtr written);

		private static string ReadString(StringCall call) {
			var st = call(null, UIntPtr.Zero, out var needed);
			if (st == Status.Ok) return "";
			if (st != Status.BufferTooSmall) throw new LoadstarException(st, "string");
			var buf = new byte[(int)(ulong)needed];
			call(buf, (UIntPtr)buf.Length, out var len).ThrowIfError("string");
			return Encoding.UTF8.GetString(buf, 0, (int)(ulong)len);
		}
	}
}
