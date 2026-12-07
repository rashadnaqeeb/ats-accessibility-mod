using Eremite.Controller;
using Eremite.Services;
using UnityEngine;

namespace ATSAccessibility.Screens {
	/// <summary>
	/// A screen over one of the game's tooltip objects that takes over the pointer while it is up: a
	/// ring of things to pick, an amount picker, a small editor opened from a slot. The game keeps
	/// one instance of each such class in its tooltips service and shows it by switching the object
	/// on, so the base finds the instance there and the screen is active while the object is on. It
	/// sits over popups and panels (<see cref="Layers.Overlay"/>), because either can open one.
	///
	/// The ready-made ones are in <c>src/Screens/Common/PickerScreens.cs</c>. A screen that opens
	/// such a widget by pressing its slot needs to do nothing else: the widget's screen takes over
	/// and gives the focus back when the widget closes.
	/// </summary>
	public abstract class TooltipScreen<T>: ViewScreen<T> where T : Component {
		public override string Key => "overlay." + typeof(T).Name.ToLowerInvariant();
		public override int Layer => Layers.Overlay;

		protected override T Locate() {
			var controller = MainController.Instance;
			var service = controller != null && controller.AppServices != null ? controller.AppServices.TooltipsService as TooltipsService : null;
			if (service == null) return null;
			return service.tooltips.TryGetValue(typeof(T), out object found) ? found as T : null;
		}

		protected override bool IsShown(T view) => view.gameObject.activeInHierarchy;
	}
}
