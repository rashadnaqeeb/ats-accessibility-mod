using System;

namespace ATSAccessibility.UI {
	/// <summary>
	/// An action a screen advertises (<see cref="Screens.Screen.GetActions"/>), distinct from
	/// <c>InputAction</c>, which is a key binding. The navigator finds an action by <see cref="Id"/>
	/// and runs it: Escape runs the screen's <see cref="ActionIds.Back"/> action.
	/// </summary>
	public sealed class ElementAction {
		public string Id { get; }
		private readonly Action _execute;

		public ElementAction(string id, Action execute) {
			Id = id;
			_execute = execute;
		}

		public void Execute() => _execute?.Invoke();
	}

	/// <summary>Action ids the navigator maps keys to.</summary>
	public static class ActionIds {
		public const string Back = "back"; // the screen's back or close (Escape)
	}
}
