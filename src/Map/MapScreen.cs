using System;
using System.Collections.Generic;
using ATSAccessibility.Input;
using ATSAccessibility.Screens;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;
using Eremite;
using UnityEngine;

namespace ATSAccessibility.Map {
	/// <summary>
	/// What the settlement screen and the world map screen share: a base screen where the map has
	/// the keyboard by default and Tab enters a HUD.
	///
	/// Nothing in the HUD is focused at first, so the arrows move the map cursor. Tab enters the
	/// HUD, whose stops are registered at load (<see cref="MapHud"/>); Tab past the last stop, or
	/// Escape, returns to the map.
	///
	/// Who gets a key:
	/// - Covered by a panel, popup or details reader: nobody here. The screen on top has the keyboard.
	/// - HUD focused: the menu keys only.
	/// - Map: the map's keys first, then the menu keys they do not use (Tab into the HUD).
	/// - Map with a mode active (placement, marking): the mode keys first, then the same.
	///
	/// Escape on the bare map is the game's own: it reaches the game, which opens its menu.
	/// </summary>
	public abstract class MapScreen: Screens.Screen {
		private static readonly InputCategory[] Covered = { };
		private static readonly InputCategory[] HudKeys = { InputCategory.UI };

		private readonly InputCategory[] _mapKeys;
		private readonly InputCategory[] _modeKeys;
		private readonly MapHud _hud;
		private readonly MapModes _modes;
		private readonly MapKeys _keys;
		private int _mapOwedSince;
		private Action _onReturn;
		private bool _mapOwedDropsOnLock;

		private object _map;           // the loaded map this screen last stood on
		private bool _arriving;        // the next focus is the first on a newly loaded map
		private bool _returning;       // focus just came back from a covering screen: "Map" may be owed
		private int _hudEmptyFrames;   // frames in a row the HUD has held the focus with nothing in it
		private float _mapOwedAt = -1; // when "Map" is due after an emptied HUD let go; -1 for none

		// "Map" after the game took something away is often only the game clearing the screen for a
		// view of its own (the capital, a result popup). It waits, and is dropped if anything covers
		// the map meanwhile. An emptied HUD waits longer: the game may still be fading its views.
		private const float MapOwedAfterEmptyHud = 1f;
		private const float MapOwedAfterReturn = 0.25f;

		// Longer than the navigator's idle render interval, so an empty HUD has been rendered empty
		// at least once more before the keyboard is taken from it.
		private const int HudEmptyLimit = 8;
		// An Escape that did something here, or was still down when focus came back, is spent: the
		// game does not get that press, in that frame or while the key stays down.
		private bool _escapeSpent;
		private int _escapeFrame = -1;

		protected MapScreen(MapHud hud, MapModes modes, MapKeys keys, InputCategory mapCategory, InputCategory? modeCategory) {
			_hud = hud;
			_modes = modes;
			_keys = keys;
			_mapKeys = new[] { mapCategory, InputCategory.UI };
			_modeKeys = modeCategory == null ? _mapKeys : new[] { modeCategory.Value, mapCategory, InputCategory.UI };
		}

		public override int Layer => 0;
		public override bool StartUnfocused => true;

		/// <summary>Spoken on coming back to the map from the HUD or from a screen that covered it.</summary>
		public override string ScreenName => Loc.T("map.name");

		/// <summary>Spoken on arriving: which map this is.</summary>
		protected abstract string ArrivalName { get; }

		/// <summary>The game object that stands for the loaded map (its controller): a different one
		/// means a different settlement or a fresh world map. Null with no map.</summary>
		protected abstract object MapIdentity { get; }

		/// <summary>The game's live camera rig for this map, or null.</summary>
		protected abstract Transform CameraRig { get; }

		/// <summary>True when something else has taken the camera for good (the mouse drags the map,
		/// the game set a target of its own): the cursor lets go until it next moves.</summary>
		protected abstract bool CameraTaken { get; }

		/// <summary>True while the game holds its camera still or moves it itself (its zoom to the
		/// capital): the cursor waits.</summary>
		protected abstract bool CameraLocked { get; }

		/// <summary>The cursor's place (a tile, a hex), shown to the game as the mouse resting there
		/// (<see cref="Tools.MapHover"/>); null for none.</summary>
		protected abstract object CursorPlace { get; }

		/// <summary>True on the world map, false on the settlement's.</summary>
		protected abstract bool IsWorld { get; }

		protected abstract CameraFollow Camera { get; }

		private bool IsCurrent => ReferenceEquals(ScreenManager.Current, this);

		/// <summary>True while a control of the HUD holds the focus. Asked of the navigator's seat,
		/// not <see cref="Navigation.HasFocus"/>: when the map is uncovered, the remembered HUD
		/// control is seated at once but only rendered some frames later, and the HUD must own the
		/// keys, and "Map" must stay unsaid, from the first frame.</summary>
		public bool HudFocused => IsCurrent && Navigation.Active is GraphNavigator navigator && navigator.CursorId != null;

		/// <summary>True while the map has the keyboard: this is the focused screen, nothing in its
		/// HUD is focused and no popup of the game's is open.</summary>
		public bool MapHasKeyboard => IsCurrent && !GamePopupOpen && !HudFocused;

		// A popup of the game's with no mod screen over it still covers the map: a sighted player
		// could not click through it either.
		private static bool GamePopupOpen => Eremite.MB.PopupsService.AnyPopupActive();

		// The map's Shift-and-letter jumps work from the HUD too.
		public override InputCategory? JumpKeys => HudFocused ? _mapKeys[0] : (InputCategory?)null;

		public override IReadOnlyList<InputCategory> InputCategories
			=> !IsCurrent || GamePopupOpen ? Covered
			: HudFocused ? HudKeys
			: _modes.Active ? _modeKeys
			: _mapKeys;

		// Escape: out of the HUD back to the map, or out of the active mode. On the bare map the
		// action is absent, and the key is the game's.
		public override IEnumerable<ElementAction> GetActions() {
			if (HudFocused)
				yield return new ElementAction(ActionIds.Back, () => ToMap());
			else if (_modes.Active)
				yield return new ElementAction(ActionIds.Back, () => {
					SpendEscape();
					_modes.HandleCancel();
				});
		}

		private void SpendEscape() {
			_escapeSpent = true;
			_escapeFrame = Time.frameCount;
		}

		private bool EscapeSpent() {
			if (!_escapeSpent) return false;
			if (Time.frameCount == _escapeFrame || InputManager.Held("ui.back")) return true;
			_escapeSpent = false;
			return false;
		}

		private void ToMap() {
			SpendEscape();
			Navigation.Blur();
			Tts.Speak(ScreenName, interrupt: true);
		}

		// The game keeps Escape (its menu, closing its own panels and popups) while the bare map
		// has the keyboard or a popup of the game's covers it. Not an Escape that already did
		// something here or on the screen that just closed: the game polls the same press later.
		public override bool AllowsGameAction(UnityEngine.InputSystem.InputAction action) {
			if (action != Eremite.MB.InputConfig.Cancel) return false; // the game's Escape
			if (!GamePopupOpen && (HudFocused || _modes.Active)) return false;
			return !EscapeSpent();
		}

		public override void Build(GraphBuilder b) => _hud.Build(b);

		// The screen can leave the stack and come back on the same map (the screen manager sets base
		// screens aside under a game popup no mod screen covers). Only a new map is an arrival, and
		// only a new map ends what belonged to the old one.
		public override void OnPush() {
			object map = MapIdentity;
			if (ReferenceEquals(map, _map)) return;
			_map = map;
			_arriving = true;
			_modes.Drop();
			Camera.Stop();
		}

		public override void OnFocus() {
			SpendEscape();
			// Arriving says which map this is. Coming back from a screen that covered the map says
			// "Map", but only if the map gets the keyboard: when focus returns to a HUD control, the
			// navigator reads that control instead. Which of the two is known once the navigator is
			// attached, which happens right after this hook: OnUpdate decides.
			if (_arriving) Tts.Speak(ArrivalName);
			else _returning = true;
			_arriving = false;
		}

		public override void OnUnfocus() {
			_returning = false;
			_mapOwedAt = -1;
		}

		/// <summary>Once the map has the keyboard again, after the screen that asks closes onto it: run
		/// <paramref name="then"/> in place of saying "Map" (a jump of the cursor, whose answer says
		/// where the player now is).</summary>
		public void OnReturn(Action then) => _onReturn = then;

		public override void OnUpdate() {
			if (_onReturn != null && !HudFocused) {
				var then = _onReturn;
				_onReturn = null;
				_returning = false;
				_mapOwedAt = -1;
				then();
			}
			if (_returning) {
				_returning = false;
				// Not into a mode (placing, moving, marking trees): the player is still in it, and
				// "Map" would say it had ended.
				if (!HudFocused && !_modes.Active) OweMap(MapOwedAfterReturn, dropOnLock: false);
			}
			ReleaseEmptyHud();
			SayOwedMap();
			Tools.MapHover.Tick(this, CursorPlace, IsWorld);
			if (Camera.Active) {
				if (CameraTaken) Camera.Stop();
				else if (!CameraLocked) Camera.Tick(CameraRig);
			}
		}

		// The HUD holds the focus but has nothing left to focus: the game hid every HUD control under
		// the player (the tutorial does). The keyboard would be dead, so it goes back to the map, as
		// Escape would send it. The game caused it, so "Map" queues, and only once it is clear the
		// map is what the player now has: not when the game was clearing the screen for a view of
		// its own (the capital, a result popup), whose own name is what the player should hear.
		private void ReleaseEmptyHud() {
			if (!HudFocused || Navigation.HasFocus) { _hudEmptyFrames = 0; return; }
			if (++_hudEmptyFrames < HudEmptyLimit) return;
			_hudEmptyFrames = 0;
			Navigation.Blur();
			OweMap(MapOwedAfterEmptyHud, dropOnLock: true);
		}

		/// <summary>The stop the player was in has emptied, and the map has the keyboard again.</summary>
		public override void OnStopGone() => OweMap(MapOwedAfterReturn, dropOnLock: true);

		// An emptied HUD with the game's input locked is the game on its way to a view of its own
		// (the zoom into the capital): that line is dropped. A return to the map is the answer to
		// the player's Escape: the game locking its input then (the camera flying back from the
		// capital) does not hold it up.
		private void OweMap(float delay, bool dropOnLock) {
			_mapOwedDropsOnLock = dropOnLock;
			_mapOwedAt = Time.unscaledTime + delay;
			_mapOwedSince = Time.frameCount;
		}

		private void SayOwedMap() {
			if (_mapOwedAt < 0) return;
			// Covered again, or the player already pressed a map key (its answer says enough).
			if (!MapHasKeyboard || _keys.LastPressFrame >= _mapOwedSince) { _mapOwedAt = -1; return; }
			if (_mapOwedDropsOnLock && MB.InputService.IsLocked()) { _mapOwedAt = -1; return; }
			if (Time.unscaledTime < _mapOwedAt) return;
			_mapOwedAt = -1;
			Tts.Speak(ScreenName);
		}

		public override void OnPop() {
			if (MapIdentity != null) return; // set aside, not gone
			// The map is gone: its mode and the camera hold go with it.
			_map = null;
			_modes.Drop();
			Camera.Stop();
		}
	}
}
