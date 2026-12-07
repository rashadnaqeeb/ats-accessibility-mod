using System;

namespace ATSAccessibility.UI {
	/// <summary>
	/// An action a screen advertises (<see cref="Screens.Screen.GetActions"/>), distinct from
	/// <c>InputAction</c>, which is a key binding. The navigator finds an action by <see cref="Id"/>
	/// and runs it: Escape runs the screen's <see cref="ActionIds.Back"/> action.
	/// </summary>
	public sealed class ElementAction {
		public string Id { get; }
		public Message Label { get; }
		private readonly Action<object> _execute;

		public ElementAction(string id, Message label, Action<object> execute) {
			Id = id;
			Label = label;
			_execute = execute;
		}

		public void Execute(object args = null) => _execute?.Invoke(args);
	}

	/// <summary>Action ids the navigator maps keys to.</summary>
	public static class ActionIds {
		public const string Back = "back"; // the screen's back or close (Escape)
	}
}
