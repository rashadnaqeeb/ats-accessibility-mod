using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite;
using UnityEngine;

namespace ATSAccessibility.Screens {
	/// <summary>
	/// A screen over one of the game's own view classes that is not a popup: a building panel, the
	/// embark view, the key binding prompt. (For a popup use <see cref="PopupScreen{T}"/>.) The
	/// screen is active while the game shows the view and goes away with it; a subclass says how
	/// to tell that the view is shown and what the screen contains.
	///
	/// The view is found once and the reference kept; only the reference: everything spoken is
	/// read from the view at the moment of speaking. A view the game destroys (a scene change) is
	/// looked for again.
	///
	/// Escape presses the view's own close control: by default the button the game itself presses
	/// on Escape (its BackableButton), else nothing.
	/// </summary>
	public abstract class ViewScreen<T>: Screen where T : Component {
		// How often a view that is not there is looked for. Finding scans the scene.
		private const float LocateEvery = 0.5f;

		private T _view;
		private float _nextLocate;
		private int _shownSince = -1;

		/// <summary>The live view while the screen is active, else null.</summary>
		protected T View { get; private set; }

		public override string Key => "view." + typeof(T).Name.ToLowerInvariant();
		public override int Layer => Layers.Panel;

		/// <summary>A view owns the keyboard while it is up: the scene's own keys (the map) are off.</summary>
		public override bool Exclusive => true;

		/// <summary>Find the view. The default finds the one instance in the scene, shown or not.</summary>
		protected virtual T Locate() => Object.FindObjectOfType<T>(true);

		/// <summary>Whether the game is showing the view now.</summary>
		protected abstract bool IsShown(T view);

		/// <summary>What the screen contains, declared fresh from the live view on every render.</summary>
		protected abstract void Build(GraphBuilder b, T view);

		/// <summary>The screen's spoken name: usually the view's own title text. Null = silent.</summary>
		protected virtual string Title(T view) => null;

		/// <summary>The control Escape presses. The default is the button the game presses on
		/// Escape for this view, when it has one.</summary>
		protected virtual Component CloseControl(T view) => BackButtonOf(view);

		/// <summary>Escape. The default presses <see cref="CloseControl"/>.</summary>
		protected virtual void Close(T view) {
			var control = CloseControl(view);
			if (control != null && !Press.Left(control)) ControlNodes.Refuse();
		}

		/// <summary>The current view, found or re-found as needed. Popups override this.</summary>
		protected virtual T Resolve() {
			if (_view != null) return _view;
			if (Time.unscaledTime < _nextLocate) return null;
			_nextLocate = Time.unscaledTime + LocateEvery;
			_view = Locate();
			return _view;
		}

		public sealed override bool IsActive() {
			var view = Resolve();
			bool shown = view != null && IsShown(view);
			if (!shown) {
				View = null;
				_shownSince = -1;
				return false;
			}
			// A view counts from the frame after it appears: the game fills in its texts while
			// showing it, sometimes after the object is already up.
			if (_shownSince < 0 || !ReferenceEquals(view, View)) {
				View = view;
				_shownSince = Time.frameCount;
			}
			return Time.frameCount > _shownSince;
		}

		public sealed override string ScreenName => View != null ? Title(View) : null;

		public sealed override void Build(GraphBuilder b) {
			if (View != null) Build(b, View);
		}

		public override IEnumerable<ElementAction> GetActions() {
			yield return new ElementAction(ActionIds.Back, Loc.Msg("common.action.close"), _ => {
				if (View != null) Close(View);
			});
		}

		/// <summary>The button the game presses on Escape inside a view: the last shown
		/// BackableButton under it. Null when the view has none.</summary>
		protected static Component BackButtonOf(Component view) {
			if (view == null) return null;
			Component found = null;
			foreach (var back in view.GetComponentsInChildren<BackableButton>(false))
				if (back.button != null) found = back.button;
			return found;
		}
	}
}
