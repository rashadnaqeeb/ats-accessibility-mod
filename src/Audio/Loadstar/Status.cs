// Vendored from WOTR's copy of Loadstar.Net (external/loadstar/bindings/csharp/Loadstar.Net/Native.cs,
// MIT). Only the status surface the speech binding needs is kept: the navigation and audio types
// are not used by this mod.

using System;

namespace Loadstar {
	/// <summary>Mirrors <c>LsStatus</c>.</summary>
	public enum Status {
		Ok = 0,
		NullPointer = 1,
		InvalidArgument = 2,
		BufferTooSmall = 3,
		NoPath = 4,
		DeviceUnavailable = 5,
		Busy = 6,
		/// <summary>Speech: the chosen voice is absent and NoFallback was set, or nothing at all can speak.</summary>
		VoiceUnavailable = 7,
		/// <summary>Speech: a feature the call needs is not in the resolved voice's set.</summary>
		NotSupported = 8,
		Panic = 100,
	}

	/// <summary>A Loadstar call that returned a status other than <see cref="Status.Ok"/>.</summary>
	public sealed class LoadstarException: Exception {
		public Status Status { get; }

		public LoadstarException(Status status, string call)
			: base(call + " returned " + status) => Status = status;
	}

	internal static class StatusExtensions {
		internal static void ThrowIfError(this Status status, string call) {
			if (status != Status.Ok) throw new LoadstarException(status, call);
		}
	}
}
