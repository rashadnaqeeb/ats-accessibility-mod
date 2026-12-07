using System;
using System.Runtime.InteropServices;
using System.Text;

namespace ATSAccessibility.Speech {
	/// <summary>
	/// The P/Invoke surface of prism.dll (https://github.com/ethindp/prism) that the plain-Prism
	/// fallback uses, checked against the Prism 0.18.4 header. Ported from brante-access, with the
	/// error codes corrected to the 0.18 numbering.
	///
	/// ABI facts: every export is cdecl; strings are NUL-terminated UTF-8, marshalled by hand;
	/// C <c>bool</c> is one byte; <c>PrismContext*</c> and <c>PrismBackend*</c> are opaque pointers.
	/// <c>prism_init</c> is called with a null config: Loadstar found that <c>prism_config_init</c>
	/// faults in the Windows x64 release, and a null config means the same defaults.
	/// </summary>
	internal static class PrismNative {
		private const string Dll = "prism";
		private const CallingConvention Cc = CallingConvention.Cdecl;

		/// <summary>Mirrors <c>PrismError</c> (Prism 0.18).</summary>
		public enum PrismError {
			Ok = 0,
			NotInitialized,
			InvalidParam,
			NotImplemented,
			NoVoices,
			VoiceNotFound,
			SpeakFailure,
			MemoryFailure,
			RangeOutOfBounds,
			Internal,
			NotSpeaking,
			NotPaused,
			AlreadyPaused,
			InvalidUtf8,
			InvalidOperation,
			AlreadyInitialized,
			BackendNotAvailable,
			Unknown,
			InvalidAudioFormat,
			InternalBackendLimitExceeded,
			BackendEnteredUndefinedState,
			LibraryLoadFailed,
			LibraryInvalid,
			IncompatibleAbi,
		}

		/// <summary>Bits of <c>prism_backend_get_features</c> that the fallback reads.</summary>
		[Flags]
		public enum BackendFeatures: ulong {
			SupportedAtRuntime = 1UL << 0,
			SupportsSpeak = 1UL << 2,
			SupportsBraille = 1UL << 4,
			SupportsOutput = 1UL << 5,
			SupportsStop = 1UL << 7,
			IsScreenReader = 1UL << 56,
			IsSpeechEngine = 1UL << 57,
		}

		[DllImport(Dll, CallingConvention = Cc, EntryPoint = "prism_init")]
		public static extern IntPtr Init(IntPtr config);

		[DllImport(Dll, CallingConvention = Cc, EntryPoint = "prism_shutdown")]
		public static extern void Shutdown(IntPtr ctx);

		[DllImport(Dll, CallingConvention = Cc, EntryPoint = "prism_registry_create_best")]
		public static extern IntPtr RegistryCreateBest(IntPtr ctx);

		[DllImport(Dll, CallingConvention = Cc, EntryPoint = "prism_backend_free")]
		public static extern void BackendFree(IntPtr backend);

		[DllImport(Dll, CallingConvention = Cc, EntryPoint = "prism_backend_get_features")]
		public static extern ulong BackendGetFeatures(IntPtr backend);

		[DllImport(Dll, CallingConvention = Cc, EntryPoint = "prism_backend_name")]
		private static extern IntPtr BackendNameRaw(IntPtr backend);

		public static string BackendName(IntPtr backend) => Utf8FromPtr(BackendNameRaw(backend));

		[DllImport(Dll, CallingConvention = Cc, EntryPoint = "prism_backend_speak")]
		private static extern PrismError BackendSpeakRaw(IntPtr backend, byte[] textUtf8, [MarshalAs(UnmanagedType.I1)] bool interrupt);

		public static PrismError BackendSpeak(IntPtr backend, string text, bool interrupt) =>
			BackendSpeakRaw(backend, Utf8(text), interrupt);

		[DllImport(Dll, CallingConvention = Cc, EntryPoint = "prism_backend_output")]
		private static extern PrismError BackendOutputRaw(IntPtr backend, byte[] textUtf8, [MarshalAs(UnmanagedType.I1)] bool interrupt);

		public static PrismError BackendOutput(IntPtr backend, string text, bool interrupt) =>
			BackendOutputRaw(backend, Utf8(text), interrupt);

		[DllImport(Dll, CallingConvention = Cc, EntryPoint = "prism_backend_stop")]
		public static extern PrismError BackendStop(IntPtr backend);

		private static byte[] Utf8(string s) {
			var len = Encoding.UTF8.GetByteCount(s);
			var buf = new byte[len + 1];
			Encoding.UTF8.GetBytes(s, 0, s.Length, buf, 0);
			return buf;
		}

		// Marshal.PtrToStringUTF8 does not exist on net472: read to the NUL ourselves.
		private static string Utf8FromPtr(IntPtr ptr) {
			if (ptr == IntPtr.Zero) return null;
			int len = 0;
			while (Marshal.ReadByte(ptr, len) != 0) len++;
			if (len == 0) return string.Empty;
			var bytes = new byte[len];
			Marshal.Copy(ptr, bytes, 0, len);
			return Encoding.UTF8.GetString(bytes);
		}
	}
}
