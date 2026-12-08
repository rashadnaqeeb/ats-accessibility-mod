using ATSAccessibility.Input;
using ATSAccessibility.Screens;

namespace ATSAccessibility.UI {
	/// <summary>
	/// Holds the active Navigator and is the entry point input dispatches into. ScreenManager
	/// re-attaches it on screen change.
	/// </summary>
	public static class Navigation {
		public static Navigator Active = new GraphNavigator();

		/// <summary>Drop every screen's navigation state and start a fresh navigator (module Dispose).</summary>
		public static void Reset() {
			Controls.FocusShow.Reset();
			Active = new GraphNavigator();
		}

		public static void Attach(Screen screen) => Active?.Attach(screen);

		/// <summary>True when something is focused (the navigator owns the keys). False on an unfocused
		/// screen like the settlement map, where the arrows belong to the map cursor.</summary>
		public static bool HasFocus => Active != null && Active.HasFocus;

		public static bool DispatchJustPressed(InputAction action) =>
			Active != null && Active.OnInputJustPressed(action);

		/// <summary>Feed typed characters to the active navigator's type-ahead search (per frame).</summary>
		public static void TickTypeahead() => Active?.TickTypeahead();

		/// <summary>Re-establish initial focus if the focused screen has focusable content but nothing is
		/// focused yet (e.g. a screen that built its content lazily after attach). Ticked each frame.</summary>
		public static void EnsureFocus() {
			Active?.EnsureFocus();
			Controls.FocusShow.On((Active as GraphNavigator)?.FocusedControl);
		}


		/// <summary>Return to the unfocused state (the map has the keyboard); see <see cref="Navigator.Blur"/>.</summary>
		public static void Blur() => Active?.Blur();

		/// <summary>Notify that a screen closed (its per-screen nav state is dropped).</summary>
		public static void ScreenClosed(Screens.Screen screen) => Active?.ScreenClosed(screen);

		/// <summary>Move focus to a graph node by id (see <see cref="Navigator.FocusNode"/>).
		/// <paramref name="quiet"/>: the node is not read, for one the player has just heard.</summary>
		public static void FocusNode(UI.Graph.ControlId id, bool quiet = false) => Active?.FocusNode(id, quiet);

		/// <summary>Move focus into a Tab-stop (see <see cref="Navigator.FocusStop"/>).</summary>
		public static void FocusStop(object stopKey) => Active?.FocusStop(stopKey);

		/// <summary>Whether Backspace, held, repeats on the focused node: true where it deletes typed
		/// text (<see cref="UI.Graph.NodeVtable.SecondaryRepeats"/>), never for a right click.</summary>
		public static bool SecondaryRepeats => Active != null && Active.SecondaryRepeats;
	}
}
