using System;

namespace ATSAccessibility.Speech {
	/// <summary>
	/// The plain-Prism fallback: one Prism context and its best backend (a running screen reader,
	/// else a synthesizer Prism picks), spoken to directly. Used when Loadstar cannot load or cannot
	/// speak. It has no voice tree, no queues and no voice settings: the profile a caller passes is
	/// ignored. Ported from brante-access's PrismHandler.
	/// </summary>
	internal sealed class PrismBackend: IFallbackBackend {
		private IntPtr _ctx = IntPtr.Zero;
		private IntPtr _backend = IntPtr.Zero;
		private PrismNative.BackendFeatures _features;

		/// <summary>The backend's own name (NVDA, JAWS, SAPI and so on); empty when none is held.</summary>
		public string Name { get; private set; } = "";

		/// <summary>Whether the held backend is a screen reader rather than a synthesizer.</summary>
		public bool IsScreenReader => (_features & PrismNative.BackendFeatures.IsScreenReader) != 0;

		/// <summary>The screen reader's user owns its voice, and a synthesizer Prism picks keeps its own settings.</summary>
		public bool TakesVoiceSettings => false;

		/// <summary>Start Prism and take its best backend. On failure everything is released and
		/// <paramref name="reason"/> says why.</summary>
		public bool Open(out string reason) {
			reason = null;
			try {
				_ctx = PrismNative.Init(IntPtr.Zero);
				if (_ctx == IntPtr.Zero) { reason = "prism_init returned null"; return false; }
				if (!Acquire(out reason)) { Close(); return false; }
				return true;
			} catch (DllNotFoundException e) {
				reason = "prism.dll could not be loaded (missing, or a library it needs is missing): " + e.Message;
			} catch (EntryPointNotFoundException e) {
				reason = "prism.dll lacks an expected export (wrong version?): " + e.Message;
			} catch (Exception e) {
				reason = "prism failed: " + e;
			}
			Close();
			return false;
		}

		/// <summary>Drop the held backend and ask Prism for the best one again, so a screen reader
		/// started after the game is found. Keeps the old one if no backend can be had.</summary>
		public bool Reacquire(out string reason) {
			reason = null;
			if (_ctx == IntPtr.Zero) { reason = "prism is not open"; return false; }
			try {
				var fresh = PrismNative.RegistryCreateBest(_ctx);
				if (fresh == IntPtr.Zero) { reason = "prism found no usable backend; keeping " + Name; return false; }
				ReleaseBackend();
				Adopt(fresh);
				return true;
			} catch (Exception e) {
				reason = "prism reacquire failed: " + e.Message;
				return false;
			}
		}

		private bool Acquire(out string reason) {
			reason = null;
			var backend = PrismNative.RegistryCreateBest(_ctx);
			if (backend == IntPtr.Zero) { reason = "prism found no usable backend"; return false; }
			Adopt(backend);
			return true;
		}

		private void Adopt(IntPtr backend) {
			_backend = backend;
			_features = (PrismNative.BackendFeatures)PrismNative.BackendGetFeatures(backend);
			Name = PrismNative.BackendName(backend) ?? "";
			Main.Log?.Log("[speech] prism backend acquired: " + (Name.Length > 0 ? Name : "<unnamed>")
				+ " (features 0x" + ((ulong)_features).ToString("X") + ")");
		}

		private void ReleaseBackend() {
			if (_backend == IntPtr.Zero) return;
			var backend = _backend;
			_backend = IntPtr.Zero;
			_features = 0;
			Name = "";
			try { PrismNative.BackendFree(backend); } catch (Exception e) { Main.Log?.Warning("[speech] prism backend free failed: " + e.Message); }
		}

		/// <summary>Release the backend and the context. Safe to call more than once and after a
		/// failed <see cref="Open"/>.</summary>
		public void Close() {
			ReleaseBackend();
			if (_ctx != IntPtr.Zero) {
				var ctx = _ctx;
				_ctx = IntPtr.Zero;
				try { PrismNative.Shutdown(ctx); } catch (Exception e) { Main.Log?.Warning("[speech] prism shutdown failed: " + e.Message); }
			}
		}

		/// <summary>Speech plus braille where the backend has both, else plain speech.</summary>
		public string Output(string text, bool interrupt, bool braille, int rate, int volume) {
			var err = Send(text, interrupt, braille);
			return err == PrismNative.PrismError.Ok ? null : err.ToString();
		}

		private PrismNative.PrismError Send(string text, bool interrupt, bool braille) {
			if (_backend == IntPtr.Zero) return PrismNative.PrismError.NotInitialized;
			if (braille && (_features & PrismNative.BackendFeatures.SupportsOutput) != 0) {
				var err = PrismNative.BackendOutput(_backend, text, interrupt);
				if (err != PrismNative.PrismError.NotImplemented) return err;
			}
			return PrismNative.BackendSpeak(_backend, text, interrupt);
		}

		public void Stop() {
			if (_backend == IntPtr.Zero) return;
			if ((_features & PrismNative.BackendFeatures.SupportsStop) == 0) return;
			PrismNative.BackendStop(_backend);
		}
	}
}
