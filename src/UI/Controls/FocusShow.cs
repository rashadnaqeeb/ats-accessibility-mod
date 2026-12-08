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
	/// Shows the game where the mod's focus is, as the mouse resting there would: the hover sound on
	/// each move, the control's own highlight, and its list scrolled so that it can be seen. Tooltips
	/// stay closed: some of the game's are small windows of their own, and Space reads the details.
	/// </summary>
	public static class FocusShow {
		private static Component _shown;

		/// <summary>The game's sound for the mouse coming over a button. For a move the player made,
		/// to this control (null for a line with no game object).</summary>
		public static void Moved(Component to) {
			// A hold button plays a hover sound of its own when the pointer comes over it (Point).
			if (to is Eremite.ChargedButton hold && hold.mouseoverSound != null && !ReferenceEquals(to, _shown)) return;
			try {
				Eremite.MB.SoundsManager?.PlayButtonMouseoverSound();
			} catch (Exception e) {
				Graph.GraphErrors.Report("hover sound threw: " + e.Message);
			}
		}

		/// <summary>The game's marking sound in place of the hover sound: the move went round from one end of a list to
		/// the other.</summary>
		public static void Wrapped() {
			try {
				var sounds = Eremite.MB.SoundsManager as SoundsManager;
				if (sounds == null) return;
				sounds.PlaySimpleEffect(sounds.buttonAudioSource, Eremite.MB.Sounds.ObjectMark);
				// The game has it far louder than its other menu sounds. Each sound sets its own volume.
				sounds.buttonAudioSource.volume *= 0.5f;
			} catch (Exception e) {
				Graph.GraphErrors.Report("wrap sound threw: " + e.Message);
			}
		}

		/// <summary>The game object focus is on now, or null for none. Called every frame.</summary>
		public static void On(Component control) {
			if (ReferenceEquals(control, _shown)) return;
			var left = _shown;
			_shown = control;
			try {
				if (left != null) Point(left, over: false);
				if (control == null) return;
				Point(control, over: true);
				ScrollTo(control);
			} catch (Exception e) {
				Graph.GraphErrors.Report("showing the focus threw: " + e.Message);
			}
		}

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

		/// <summary>Take the highlight off (module Dispose).</summary>
		public static void Reset() => On(null);
	}
}
