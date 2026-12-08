using ATSAccessibility.Input;
using ATSAccessibility.Screens;
using ATSAccessibility.UI.Announcements;

namespace ATSAccessibility.UI {
	/// <summary>
	/// The navigation contract <see cref="Navigation"/> drives: bind to a screen, consume input, keep
	/// focus established, and announce focus changes. The implementation is
	/// <see cref="GraphNavigator"/> (the key-graph core), where announcements are PULL-based: focus
	/// is diffed per frame and a change speaks exactly once no matter what caused it, so
	/// implementations and screens never make per-callsite announce decisions. The base carries only
	/// the contract and the speech helper.
	/// </summary>
	public abstract class Navigator {
		protected Screen Screen { get; set; }

		/// <summary>True when the navigator owns the keys (something is focused); false on an
		/// unfocused screen, where the map has the keyboard.</summary>
		public abstract bool HasFocus { get; }

		/// <summary>Bind to a screen. Re-attaching the SAME screen means "content changed" (focus and
		/// announce memory survive); a new screen resets both.</summary>
		public abstract void Attach(Screen screen);

		/// <summary>Drop focus back to the screen's unfocused state — the same place Tab-off-the-end
		/// lands. On a <see cref="Screen.StartUnfocused"/> screen the keyboard returns to the map and
		/// stays there; on other screens focus re-establishes next frame, so callers should only blur
		/// screens that start unfocused.</summary>
		public abstract void Blur();

		/// <summary>The per-frame pull, called after the focused screen updates: (re)establish focus
		/// when the screen has focusable content, and announce any focus change exactly once.</summary>
		public abstract void EnsureFocus();

		public abstract bool OnInputJustPressed(InputAction action);

		/// <summary>Per-frame hook for typed-character input (type-ahead search).</summary>
		public virtual void TickTypeahead() { }

		/// <summary>A screen closed (stack pop without <see cref="Screen.KeepStateOnPop"/>, or a child
		/// page removed): drop its per-screen state so reopening starts fresh (and the map doesn't
		/// leak one-shot child instances). Covered-but-alive screens always keep theirs.</summary>
		public virtual void ScreenClosed(Screen screen) { }

		/// <summary>Move focus to a graph node by id. <see cref="EnsureFocus"/> applies the request at
		/// the next render that has content, so a node an action has just added can be focused; when
		/// the node is not in that render, the request is dropped.</summary>
		public virtual void FocusNode(Graph.ControlId id, bool quiet = false) { }

		/// <summary>Move focus into a Tab-stop, on its remembered node, else its selected one, else its
		/// first (a wizard landing on the new page's content after Next; a screen seating a section
		/// whose node keys vary per state).</summary>
		public virtual void FocusStop(object stopKey) { }

		/// <summary>Whether Backspace, held, repeats on the focused node (it deletes typed text there).</summary>
		public virtual bool SecondaryRepeats => false;

		// interrupt: true for speech that answers a key just pressed (a focus move, a command's result),
		// so held key-repeat reads where you land instead of backing up a queue; false for everything
		// else (screen-entry and landing readouts, live changes).
		protected static void Speak(string text, bool interrupt = false) {
			if (!string.IsNullOrEmpty(text)) Tts.Speak(text, interrupt);
		}
	}
}
