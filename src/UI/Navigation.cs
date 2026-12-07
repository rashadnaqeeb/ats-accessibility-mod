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
		public static void Reset() => Active = new GraphNavigator();

		public static void Attach(Screen screen) => Active?.Attach(screen);

		/// <summary>True when something is focused (the navigator owns the keys). False on an unfocused
		/// screen like the settlement map, where the arrows belong to the map cursor.</summary>
		public static bool HasFocus => Active != null && Active.HasFocus;

		public static bool DispatchJustPressed(InputAction action) =>
			Active != null && Active.OnInputJustPressed(action);

		/// <summary>Feed typed characters to the active navigator's type-ahead search (per frame).</summary>
		public static void TickTypeahead() => Active?.TickTypeahead();

		public static void AnnounceCurrent() => Active?.AnnounceCurrent();

		/// <summary>Re-establish initial focus if the focused screen has focusable content but nothing is
		/// focused yet (e.g. a screen that built its content lazily after attach). Ticked each frame.</summary>
		public static void EnsureFocus() => Active?.EnsureFocus();


		/// <summary>Return to the unfocused state (the map has the keyboard); see <see cref="Navigator.Blur"/>.</summary>
		public static void Blur() => Active?.Blur();

		/// <summary>Notify that a screen closed (its per-screen nav state is dropped).</summary>
		public static void ScreenClosed(Screens.Screen screen) => Active?.ScreenClosed(screen);

		/// <summary>Move focus to a graph node by id (graph-native screens).</summary>
		public static void FocusNode(UI.Graph.ControlId id, bool announce = true) => Active?.FocusNode(id, announce);

		/// <summary>Move focus to the first node of a Tab-stop (graph-native screens).</summary>
		public static void FocusStop(object stopKey) => Active?.FocusStop(stopKey);

		/// <summary>Whether Backspace, held, repeats on the focused node: true where it deletes typed
		/// text (<see cref="UI.Graph.NodeVtable.SecondaryRepeats"/>), never for a right click.</summary>
		public static bool SecondaryRepeats => Active != null && Active.SecondaryRepeats;

		/// <summary>The Tab-stop the focused node belongs to, or null.</summary>
		public static object FocusedStopKey => Active?.FocusedStopKey;
	}
}
