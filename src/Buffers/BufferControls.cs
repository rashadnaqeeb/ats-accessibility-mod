namespace ATSAccessibility.Buffers {
	/// <summary>
	/// The four buffer review actions: next and previous buffer (announcing the buffer's name and its
	/// current line), next and previous line within the current buffer (announcing just the line).
	/// Speech interrupts so rapid scrolling stays responsive. The area that owns the buffers registers
	/// the actions and binds these handlers.
	/// </summary>
	internal static class BufferControls {
		public static void NextBuffer() { BufferManager.Instance.MoveToNext(); ReportBuffer(); }
		public static void PrevBuffer() { BufferManager.Instance.MoveToPrevious(); ReportBuffer(); }

		public static void NextItem() {
			var b = BufferManager.Instance.CurrentBuffer;
			b?.MoveToNext();
			ReportItem(b);
		}

		public static void PrevItem() {
			var b = BufferManager.Instance.CurrentBuffer;
			b?.MoveToPrevious();
			ReportItem(b);
		}

		// Switching buffers reads "<buffer>: <current line>" (or empty / none).
		private static void ReportBuffer() {
			var b = BufferManager.Instance.CurrentBuffer;
			if (b == null) { Tts.Speak(Loc.T("common.buffers.none"), interrupt: true); return; }
			if (b.IsEmpty) { Tts.Speak(Loc.T("common.buffers.empty", new { buffer = b.Label }), interrupt: true); return; }
			Tts.Speak(Loc.T("common.buffers.current", new { buffer = b.Label, item = b.CurrentItem ?? "" }), interrupt: true);
		}

		// Moving within a buffer reads just the landed line.
		private static void ReportItem(Buffer b) {
			if (b == null) { Tts.Speak(Loc.T("common.buffers.no_selected"), interrupt: true); return; }
			if (b.IsEmpty) { Tts.Speak(Loc.T("common.buffers.empty", new { buffer = b.Label }), interrupt: true); return; }
			var item = b.CurrentItem;
			if (item != null) Tts.Speak(item, interrupt: true);
		}
	}
}
