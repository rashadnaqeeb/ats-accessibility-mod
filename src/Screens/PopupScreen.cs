using System;
using System.Collections.Generic;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite.Controller;
using Eremite.Services;
using Eremite.View.Popups;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens {
	/// <summary>
	/// A screen over one of the game's popup classes. It is active while the game shows a popup of
	/// class <typeparamref name="T"/>, sits where the game's own popup order puts that popup (the
	/// popup the game has on top is the focused screen), and goes away with it.
	///
	/// Used as it is, it reads the popup as its texts and plain controls in order
	/// (<see cref="ViewReader"/>): enough for a message with buttons, and one line to register:
	/// <c>ScreenManager.Register(new PopupScreen&lt;DLCLandingPopup&gt;(title: p => p.headerText))</c>. A popup with slots,
	/// lists or anything the player must understand gets a subclass that overrides
	/// <see cref="Build"/> and declares the content itself.
	///
	/// A popup with no screen registered for its class is not read, and while it is on top every
	/// mod screen under it stands aside so the game keeps its own keys there.
	///
	/// Escape presses the popup's close control: by default the button the game itself presses on
	/// Escape (its BackableButton), else the click catcher behind the popup when the game lets a
	/// click there close it. Override <see cref="ViewScreen{T}.CloseControl"/> when the popup has
	/// a better one.
	/// </summary>
	public class PopupScreen<T>: ViewScreen<T>, IPopupScreen where T : Popup {
		private readonly string _titleKey;
		private readonly Func<T, TMP_Text> _title;
		private readonly Func<T, Component> _close;
		private readonly Func<T, Component> _content;
		private readonly Func<bool> _keepPlace;

		public override bool KeepStateOnPop => _keepPlace != null && _keepPlace();

		/// <summary>A screen for a popup of class <typeparamref name="T"/>.</summary>
		/// <param name="title">The popup's own title text. It is spoken as the screen's name when the
		/// popup opens and left out of the lines, so focus lands on the message under it. Needed
		/// only when the title is not the content object's "HeaderText" or "Header" child, which
		/// is found by itself.</param>
		/// <param name="titleKey">A mod string to use as the name when the popup shows no title.</param>
		/// <param name="close">The control Escape presses, when the default finds the wrong one.</param>
		/// <param name="content">The object to read, when the popup's content object also holds
		/// things that are not the popup's own (the game menu carries two HUD panels).</param>
		/// <param name="keepPlace">Asked when the popup goes away: true means it will come back on
		/// the control the player was on. For a popup the game hides and shows again around another
		/// one (the game menu around the options): answer whether that other one is up.</param>
		public PopupScreen(Func<T, TMP_Text> title = null, string titleKey = null, Func<T, Component> close = null,
			Func<T, Component> content = null, Func<bool> keepPlace = null) {
			_content = content;
			_keepPlace = keepPlace;
			_title = title;
			_titleKey = titleKey;
			_close = close;
		}

		protected override string Title(T popup) {
			var text = TitleText(popup);
			if (text != null && !string.IsNullOrWhiteSpace(text.text)) return text.text;
			return _titleKey != null ? Loc.T(_titleKey) : null;
		}

		/// <summary>The popup's own title text: the one the constructor was given, else the one the
		/// game's popups keep, in no field, as a plain child of their content object named
		/// "HeaderText" or "Header" (<see cref="PopupScreens.Header"/>). Null when it has none.</summary>
		protected TMP_Text TitleText(T popup) => _title != null ? _title(popup) : PopupScreens.Header(popup);

		public override string Key => "popup." + typeof(T).Name.ToLowerInvariant();

		public override int Layer => View != null ? Layers.Popup + PopupScreens.Depth(View) : Layers.Popup;

		// Every popup closes onto the map. Not the game's yes or no question, which is asked about the
		// control the player just pressed, nor the encyclopedia, looked up from a line of a list.
		public override bool IsPlayerWindow => typeof(T) != typeof(Eremite.View.DecisionPopup) && typeof(T) != typeof(Eremite.View.UI.Wiki.WikiPopup);

		public bool Claims(Popup popup) => popup is T;

		// The game's popup list is the place to look, and cheap: it is asked every frame.
		protected sealed override T Resolve() => Locate();

		protected sealed override T Locate() {
			var shown = PopupScreens.Shown;
			for (int i = 0; i < shown.Count; i++) // by index: a foreach would box an enumerator, 65 times a frame
				if (shown[i] is T mine) return mine;
			return null;
		}

		protected override bool IsShown(T popup) => true; // Resolve only returns shown popups

		protected override Component CloseControl(T popup) {
			if (_close != null) return _close(popup);
			var back = BackButtonOf(popup);
			if (back != null) return back;
			return Press.CanPress(popup.blendButton) ? popup.blendButton : null;
		}

		protected override bool ClosesApart(T popup, Component close) => !ReferenceEquals(close, popup.blendButton);

		protected override void Build(GraphBuilder b, T popup) {
			var content = _content != null ? _content(popup) : null;
			var cross = Cross(popup);
			Reader(b, popup).Skip(cross).Read(content != null ? content.transform : Content(popup));
			if (cross != null) b.Close(cross);
		}

		/// <summary>The popup's close cross: its close control when that is a button nothing names
		/// (no text, no tooltip). The plain reader would leave such a button out, so it is added
		/// last, as "Close". A dialogue that declares its own content ends with <c>b.Close</c> too; a
		/// window with Tab stops has no Close: Escape does the same. Null when the close control has a name of its own (it is
		/// then read in its place) or is the click catcher behind the popup.</summary>
		protected Component Cross(T popup) {
			var close = CloseControl(popup);
			if (close == null || ReferenceEquals(close, popup.blendButton)) return null;
			return string.IsNullOrWhiteSpace(ControlLabels.Of(close)) ? close : null;
		}

		/// <summary>A reader set up for this popup: it leaves out the click catcher behind it.</summary>
		protected ViewReader Reader(GraphBuilder b, T popup)
			=> new ViewReader(b).Skip(popup.blendButton, TitleText(popup));

		/// <summary>The object that holds what the popup shows.</summary>
		protected static Transform Content(T popup) => popup.content != null ? popup.content : popup.transform;
	}

	/// <summary>Marks a screen that covers a game popup class.</summary>
	public interface IPopupScreen {
		bool Claims(Popup popup);
	}

	/// <summary>The game's shown popups, read live from its popup service, and which of them a mod
	/// screen covers.</summary>
	public static class PopupScreens {
		private static readonly List<Popup> _shown = new List<Popup>();
		private static int _shownFrame = -1;

		/// <summary>The popups the game is showing, top first. The game's list can hold a popup that
		/// was destroyed or switched off without being closed; those are left out.</summary>
		public static IReadOnlyList<Popup> Shown {
			get {
				if (_shownFrame == Time.frameCount) return _shown;
				_shownFrame = Time.frameCount;
				_shown.Clear();
				var controller = MainController.Instance;
				var service = controller != null && controller.AppServices != null ? controller.AppServices.PopupsService as PopupsService : null;
				if (service == null) return _shown;
				foreach (var popup in service.activePopups)
					if (popup != null && popup.gameObject.activeInHierarchy && popup.IsShown()) _shown.Add(popup);
				return _shown;
			}
		}

		/// <summary>A popup's title text when it is in no field of the popup class: the child of
		/// the popup's content object with this name. Without a name, "HeaderText" (most popups)
		/// and then "Header" (a few) are tried. Null when there is none.</summary>
		public static TMP_Text Header(Popup popup, string name = null) {
			if (popup == null || popup.content == null) return null;
			if (name != null) return TextAt(popup.content, name);
			return TextAt(popup.content, "HeaderText") ?? TextAt(popup.content, "Header");
		}

		private static TMP_Text TextAt(Transform content, string name) {
			var child = content.Find(name);
			return child != null ? child.GetComponent<TMP_Text>() : null;
		}

		/// <summary>The popup on top, or null.</summary>
		public static Popup Top => Shown.Count > 0 ? Shown[0] : null;

		/// <summary>How many shown popups are under this one.</summary>
		public static int Depth(Popup popup) {
			var shown = Shown;
			for (int i = 0; i < shown.Count; i++)
				if (ReferenceEquals(shown[i], popup)) return shown.Count - 1 - i;
			return 0;
		}

		/// <summary>Whether a registered screen covers this popup's class.</summary>
		public static bool Covered(Popup popup) {
			foreach (var screen in ScreenManager.Registered)
				if (screen is IPopupScreen cover && cover.Claims(popup)) return true;
			return false;
		}

		/// <summary>The screen manager's floor: while the popup on top has no screen, only what
		/// shows over popups (the feedback form, the error message) and the mod's own menus stay
		/// active.</summary>
		public static int Floor() {
			var top = Top;
			return top != null && !Covered(top) ? Layers.Overlay : int.MinValue;
		}
	}
}
