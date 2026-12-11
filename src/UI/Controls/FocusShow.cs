using System;
using System.Collections.Generic;
using ATSAccessibility.UI.Tooltips;
using Eremite.Sound;
using Eremite.View;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ATSAccessibility.UI.Controls {
	/// <summary>
	/// Shows the game where the mod's focus is, as the mouse resting there would, for a sighted
	/// onlooker: the hover sound on each move, the control's own highlight, its list scrolled so
	/// that it can be seen, and its tooltip when that is one of the game's plain text boxes. The
	/// game's larger tooltips, small windows of their own, would cover what is being moved over:
	/// they show while the control's details are open (<see cref="Pin"/>), Space being the
	/// player's way to them.
	///
	/// A tooltip is the control's own or, when it has none, the nearest one above it: the mouse
	/// over a control is over the slot that holds it too.
	/// </summary>
	public static class FocusShow {
		// How far above a control the trigger of its tooltip may be.
		private const int MaxAncestors = 4;

		private static Component _shown;
		private static bool _shownWhole; // with every tooltip, not only a plain one
		private static List<IPointerEnterHandler> _tips; // the tooltip triggers sent the pointer

		// The control whose details are open, and the page: its tooltips stay up until the page closes.
		private static Component _pinned;
		private static Screens.Screen _pinPage;

		/// <summary>The game's sound for the mouse coming over a button. For a move the player made,
		/// to this control (null for a line with no game object).</summary>
		public static void Moved(Component to) {
			// A hold button plays a hover sound of its own when the pointer comes over it (Point).
			if (to is Eremite.ChargedButton hold && hold.mouseoverSound != null && !ReferenceEquals(to, _shown)) return;
			try {
				if (!Quick(Eremite.MB.Sounds.ButtonMouseover, 1f)) Eremite.MB.SoundsManager?.PlayButtonMouseoverSound();
			} catch (Exception e) {
				Graph.GraphErrors.Report("hover sound threw: " + e.Message);
			}
		}

		/// <summary>The game's marking sound in place of the hover sound: the move went round from one end of a list to
		/// the other.</summary>
		public static void Wrapped() {
			try {
				// The game has it far louder than its other menu sounds: at half.
				if (Quick(Eremite.MB.Sounds.ObjectMark, 0.5f)) return;
				var sounds = Eremite.MB.SoundsManager as SoundsManager;
				if (sounds == null) return;
				sounds.PlaySimpleEffect(sounds.buttonAudioSource, Eremite.MB.Sounds.ObjectMark);
				sounds.buttonAudioSource.volume *= 0.5f; // each sound sets its own volume
			} catch (Exception e) {
				Graph.GraphErrors.Report("wrap sound threw: " + e.Message);
			}
		}

		// A game sound of the focus moving, played through the mod's own output (Audio.Cues) rather
		// than Unity's, which comes tens of milliseconds behind the speech: at the volume the game
		// gives it (its own, the effects slider, the master slider), cutting the last such sound as
		// the game's one button source does. False when it cannot (no output, a clip whose samples
		// cannot be read): the caller plays it through the game.
		private static bool Quick(Eremite.Model.Sound.SoundModel model, float scale) {
			var clip = model != null ? model.Clip : null;
			if (clip == null || !Audio.Cues.Available) return false;
			uint? buffer = Audio.Cues.Buffer("game/" + clip.name, () => {
				var samples = new float[clip.samples * clip.channels];
				return clip.GetData(samples, 0) ? (samples, clip.channels, clip.frequency) : ((float[])null, 1, 1);
			});
			if (buffer == null) return false;
			if (Eremite.MB.SoundsManager is SoundsManager manager && manager.AreSoundsLocked) return true; // silent, as the game is
			float gain = model.GetVolume() * Eremite.MB.ClientPrefsService.EffectsVolume.Value * AudioListener.volume * scale * Audio.Cues.AsUnity;
			Audio.Cues.Fire(Audio.Cues.Interface, buffer, gain, model.GetPitch(), 0f);
			return true;
		}

		/// <summary>The game object focus is on now, or null for none. Called every frame.</summary>
		public static void On(Component control) {
			bool whole = false;
			if (_pinPage != null) {
				if (_pinPage.ParentScreen != null && _pinned != null) {
					control = _pinned;
					whole = true;
				} else {
					_pinPage = null;
					_pinned = null;
				}
			}
			if (ReferenceEquals(control, _shown) && whole == _shownWhole) return;
			var left = _shown;
			bool moved = !ReferenceEquals(control, left);
			_shown = control;
			_shownWhole = whole;
			try {
				Tips(over: false);
				if (left != null && moved) Point(left, over: false);
				if (control == null) return;
				if (moved) {
					Point(control, over: true);
					ScrollTo(control);
				}
				_tips = TipsOf(control, whole);
				Tips(over: true);
			} catch (Exception e) {
				Graph.GraphErrors.Report("showing the focus threw: " + e.Message);
			}
		}

		/// <summary>Keep the tooltips of <paramref name="control"/> up, every one of them, while the
		/// details <paramref name="page"/> opened from it is open.</summary>
		public static void Pin(Component control, Screens.Screen page) {
			if (control == null || page == null) return;
			_pinned = control;
			_pinPage = page;
		}

		/// <summary>The tooltip shown for the focus was taken down by a read of it (the pointer's
		/// exit, as <see cref="Tooltips.TooltipReader"/> sends it): bring it back.</summary>
		public static void Again() {
			try {
				Tips(over: true);
			} catch (Exception e) {
				Graph.GraphErrors.Report("showing the tooltip again threw: " + e.Message);
			}
		}

		// The control's highlight and the like: its pointer handlers that show no tooltip.
		private static void Point(Component control, bool over) {
			var eventSystem = EventSystem.current;
			if (eventSystem == null) return;
			var pointer = new PointerEventData(eventSystem);
			var handlers = new List<MonoBehaviour>();
			control.GetComponents(handlers);
			foreach (var handler in handlers) {
				if (!(handler is IPointerEnterHandler enter) || !TooltipSources.NeverATooltip(enter)) continue;
				if (handler is ButtonSound || handler is MultiButtonSound) continue; // Moved plays it
				if (over) enter.OnPointerEnter(pointer);
				else if (handler is IPointerExitHandler exit) exit.OnPointerExit(pointer);
			}
		}

		private static void Tips(bool over) {
			var tips = _tips;
			if (!over) _tips = null;
			if (tips == null || tips.Count == 0) return;
			var eventSystem = EventSystem.current;
			if (eventSystem == null) return;
			var pointer = new PointerEventData(eventSystem);
			foreach (var tip in tips) {
				if (!(tip is Behaviour behaviour) || behaviour == null || !behaviour.isActiveAndEnabled) continue;
				try {
					if (over) tip.OnPointerEnter(pointer);
					else if (tip is IPointerExitHandler exit) exit.OnPointerExit(pointer);
				} catch (Exception e) {
					// A trigger whose tooltip is not in this scene throws: it has nothing to show.
					Main.Log?.Log("[focus] tooltip of " + behaviour.name + " refused the pointer: " + e.Message);
				}
			}
		}

		// The tooltip triggers of the control, or of the nearest object above it that has any: only
		// those of the game's plain text boxes, unless every tooltip is wanted.
		private static List<IPointerEnterHandler> TipsOf(Component control, bool whole) {
			var tips = new List<IPointerEnterHandler>();
			Transform at = control.transform;
			for (int i = 0; i <= MaxAncestors && at != null; i++, at = at.parent) {
				bool any = false;
				foreach (var handler in at.GetComponents<IPointerEnterHandler>()) {
					if (TooltipSources.NeverATooltip(handler)) continue;
					if (handler is Behaviour behaviour && !behaviour.isActiveAndEnabled) continue;
					any = true;
					if (whole || Plain(handler)) tips.Add(handler);
				}
				if (any || at.GetComponent<Canvas>() != null) break;
			}
			return tips;
		}

		// The triggers of the game's plain tooltip, a box of a header and some text.
		private static bool Plain(IPointerEnterHandler handler)
			=> handler is Eremite.View.HUD.SimpleTooltipTrigger || handler is Eremite.View.HUD.SimpleTooltipRemoteTrigger;

		// Move every list the control is in just far enough that the whole control is inside its window.
		private static void ScrollTo(Component control) {
			var target = control.transform as RectTransform;
			if (target == null) return;
			for (var scroll = control.GetComponentInParent<ScrollRect>(); scroll != null;
				scroll = scroll.transform.parent != null ? scroll.transform.parent.GetComponentInParent<ScrollRect>() : null) {
				if (scroll.content == null || !target.IsChildOf(scroll.content)) continue;
				var window = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
				var item = RectTransformUtility.CalculateRelativeRectTransformBounds(window, target);
				Vector2 shift = Vector2.zero;
				if (scroll.vertical) shift.y = Into(item.min.y, item.max.y, window.rect.yMin, window.rect.yMax, keepMax: true);
				if (scroll.horizontal) shift.x = Into(item.min.x, item.max.x, window.rect.xMin, window.rect.xMax, keepMax: false);
				if (shift == Vector2.zero) continue;
				scroll.StopMovement();
				scroll.content.position += window.TransformVector(shift);
			}
		}

		// How far to move a span so it lies inside a window. One longer than the window shows its
		// start: the top (the larger y), or the left (the smaller x).
		private static float Into(float min, float max, float low, float high, bool keepMax) {
			if (max - min > high - low) return keepMax ? high - max : low - min;
			if (max > high) return high - max;
			return min < low ? low - min : 0f;
		}

		/// <summary>Take the highlight and the tooltip off (module Dispose).</summary>
		public static void Reset() {
			_pinned = null;
			_pinPage = null;
			On(null);
		}
	}
}
