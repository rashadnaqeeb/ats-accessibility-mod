using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite;
using Eremite.Controller;
using Eremite.Services;
using UnityEngine;

namespace ATSAccessibility.Screens {
	/// <summary>
	/// A screen over one of the game's own view classes that is not a popup: a building panel, the
	/// embark view, the key binding prompt. (For a popup use <see cref="PopupScreen{T}"/>.) The
	/// screen is active while the game shows the view and goes away with it; a subclass says how
	/// to tell that the view is shown and what the screen contains.
	///
	/// The view is found once (<see cref="Locate"/>) and the reference kept; only the reference:
	/// everything spoken is read from the view at the moment of speaking. A view the game destroys
	/// (a scene change) is looked for again.
	///
	/// Escape presses the view's own close control: by default the button the game itself presses
	/// on Escape (its BackableButton); else, for a view that takes the game's Escape itself, that
	/// view's own back handler; else nothing.
	///
	/// When the view object is swapped for another, or turns to a new <see cref="Subject"/>, while
	/// shown, the screen starts afresh in place: its name is spoken again and focus goes to the top,
	/// and the screen under it is not read in between.
	/// </summary>
	public abstract class ViewScreen<T>: Screen where T : Component {
		// How often a view that is not there is looked for. Finding scans the scene.
		private const float LocateEvery = 0.5f;

		private T _view;
		private float _nextLocate;
		private int _shownSince = -1;
		private object _subject;
		private bool _subjectFailed;

		/// <summary>The live view while the screen is active, else null.</summary>
		protected T View { get; private set; }

		public override string Key => "view." + typeof(T).Name.ToLowerInvariant();
		public override int Layer => Layers.Panel;

		/// <summary>A view owns the keyboard while it is up: the scene's own keys (the map) are off.</summary>
		public override bool Exclusive => true;

		/// <summary>Find the view object, shown or not; null when it does not exist now. Called at
		/// most twice a second while the view is missing, and not at all once it is found. Take it
		/// from where the game already holds it (a static, a field of a controller, a child of a
		/// popup). Only when nothing holds it, search the scene with
		/// <c>Object.FindObjectOfType&lt;T&gt;(true)</c>, and then only in the scene that has it.</summary>
		protected abstract T Locate();

		/// <summary>Whether the game is showing the view now.</summary>
		protected abstract bool IsShown(T view);

		/// <summary>What the screen contains, declared fresh from the live view on every render.</summary>
		protected abstract void Build(GraphBuilder b, T view);

		/// <summary>The screen's spoken name: usually the view's own title text. Null = silent.</summary>
		protected virtual string Title(T view) => null;

		/// <summary>What the view is showing, when one view object serves many things in turn (a
		/// building panel and its building, moved on by "next building"). When the object returned
		/// here changes, the screen starts afresh: its name is spoken again and focus goes back to
		/// the top. Return the game's own object (compared by reference). Null = the view has no
		/// such subject.</summary>
		protected virtual object Subject(T view) => null;

		// The building or creature a panel shows, else the figure drawn in the window.
		public override IEnumerable<object> LookThings {
			get {
				if (View == null) yield break;
				yield return Subject(View);
				yield return View;
			}
		}

		/// <summary>The control Escape presses. The default is the button the game presses on
		/// Escape for this view, when it has one.</summary>
		protected virtual Component CloseControl(T view) => BackButtonOf(view);

		public override bool HasCloseBeside(ControlId only) {
			var close = View != null ? CloseControl(View) : null;
			return close != null && GraphBuilderControls.Shown(close) && !ReferenceEquals(only.Reference, close) && ClosesApart(View, close);
		}

		/// <summary>Whether the close control is a button the game shows, not a place to click.</summary>
		protected virtual bool ClosesApart(T view, Component close) => true;

		/// <summary>Escape. The default presses <see cref="CloseControl"/>. A view with no such
		/// control that takes the game's Escape itself (it implements the game's IBackable: building
		/// panels, the pick rings) is sent exactly that, its own <c>Back()</c>.</summary>
		protected virtual void Close(T view) {
			var control = CloseControl(view);
			if (control != null) {
				if (!Press.Left(control)) ControlNodes.Refuse();
			} else if (view is IBackable backable) {
				backable.Back();
			}
		}

		/// <summary>The current view. The default keeps the one <see cref="Locate"/> found until the
		/// game destroys it. Override it to read the view every frame when the game swaps the object
		/// and holds the current one somewhere cheap (a static: the open building panel).</summary>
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
				_subject = null;
				_shownSince = -1;
				return false;
			}
			// A view counts from the frame after it appears: the game fills in its texts while
			// showing it, sometimes after the object is already up.
			// The same goes for a view object swapped for another, and for the same view turned to a
			// new subject: the screen leaves for a frame and comes back, named again, focus at the top.
			object subject;
			try {
				subject = Subject(view);
			} catch (Exception e) {
				// The screen stays up on the subject it had.
				if (!_subjectFailed) Main.Log?.Error("[screens] Subject threw for '" + Key + "': " + e.Message);
				_subjectFailed = true;
				subject = _subject;
			}
			if (_shownSince < 0 || !ReferenceEquals(view, View) || !ReferenceEquals(subject, _subject)) {
				// A view that has just appeared holds the stack still for its one frame of waiting:
				// when the game closes one popup and opens the next in the same call, the screen
				// under both must not get the focus, and be read, for the frame in between.
				ScreenManager.NoteArrival();
				// A view swapped or turned to a new subject while shown: the screen stays on the
				// stack (the screen under it never gets the focus) and starts afresh.
				if (_shownSince >= 0) ScreenManager.Restart(this);
				View = view;
				_subject = subject;
				_shownSince = Time.frameCount;
			}
			return Time.frameCount > _shownSince;
		}

		public sealed override string ScreenName => View != null ? Title(View) : null;

		public sealed override void Build(GraphBuilder b) {
			if (View != null) Build(b, View);
		}

		public override IEnumerable<ElementAction> GetActions() {
			yield return new ElementAction(ActionIds.Back, () => {
				if (View != null) Close(View);
			});
		}

		/// <summary>The button the game presses on Escape inside a view: the most recently
		/// registered BackableButton under it, as the game's own back handling picks the most
		/// recent. Null when the view has none.</summary>
		protected static Component BackButtonOf(Component view) {
			if (view == null) return null;
			var controller = MainController.Instance;
			var service = controller != null && controller.AppServices != null ? controller.AppServices.BackableService as BackableService : null;
			if (service == null) return null;
			for (int i = service.list.Count - 1; i >= 0; i--)
				if (service.list[i] is BackableButton back && back != null && back.button != null
					&& back.transform.IsChildOf(view.transform) && back.gameObject.activeInHierarchy)
					return back.button;
			return null;
		}
	}
}
