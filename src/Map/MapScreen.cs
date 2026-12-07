using System.Collections.Generic;
using ATSAccessibility.Input;
using ATSAccessibility.Screens;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;
using UnityEngine;

namespace ATSAccessibility.Map {
	/// <summary>
	/// What the settlement screen and the world map screen share: a base screen where the map has
	/// the keyboard by default and Tab enters a HUD.
	///
	/// Nothing in the HUD is focused at first, so the arrows move the map cursor. Tab enters the
	/// HUD, whose stops other threads register (<see cref="MapHud"/>); Tab past the last stop, or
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
		private static readonly InputCategory[] HudFocused = { InputCategory.UI };

		// The game's name for Escape in its input config (InputConfig.Default.Cancel).
		private const string GameCancel = "Cancel";

		private readonly InputCategory[] _mapKeys;
		private readonly InputCategory[] _modeKeys;
		private readonly MapHud _hud;
		private readonly MapModes _modes;

		private object _map;           // the loaded map this screen last stood on
		private bool _arriving;        // the next focus is the first on a newly loaded map
		private int _sayMapAfter = -1; // the frame of a return to the map, whose "Map" is still owed
		// An Escape that did something here, or was still down when focus came back, is spent: the
		// game does not get that press, in that frame or while the key stays down.
		private bool _escapeSpent;
		private int _escapeFrame = -1;

		protected MapScreen(MapHud hud, MapModes modes, InputCategory mapCategory, InputCategory? modeCategory) {
			_hud = hud;
			_modes = modes;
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

		protected abstract CameraFollow Camera { get; }

		/// <summary>Declared instead of the HUD while no stop is registered.</summary>
		protected abstract void BuildPlaceholder(GraphBuilder b);

		private bool IsCurrent => ReferenceEquals(ScreenManager.Current, this);

		// A popup of the game's with no mod screen over it still covers the map: a sighted player
		// could not click through it either.
		private static bool GamePopupOpen => Eremite.MB.PopupsService.AnyPopupActive();

		public override IReadOnlyList<InputCategory> InputCategories
			=> !IsCurrent || GamePopupOpen ? Covered
			: Navigation.HasFocus ? HudFocused
			: _modes.Active ? _modeKeys
			: _mapKeys;

		// Escape: out of the HUD back to the map, or out of the active mode. On the bare map the
		// action is absent, and the key is the game's.
		public override IEnumerable<ElementAction> GetActions() {
			if (Navigation.HasFocus)
				yield return new ElementAction(ActionIds.Back, Loc.Msg("map.name"), _ => ToMap());
			else if (_modes.Active)
				yield return new ElementAction(ActionIds.Back, Loc.Msg("map.name"), _ => {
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
		public override bool AllowsGameAction(string actionName) {
			if (actionName != GameCancel) return false;
			if (!GamePopupOpen && (Navigation.HasFocus || _modes.Active)) return false;
			return !EscapeSpent();
		}

		public override void Build(GraphBuilder b) {
			if (_hud.Count > 0) _hud.Build(b);
			else BuildPlaceholder(b);
		}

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
			// navigator reads that control instead. Which of the two is known a frame from now.
			if (_arriving) Tts.Speak(ArrivalName);
			else _sayMapAfter = Time.frameCount;
			_arriving = false;
		}

		public override void OnUnfocus() => _sayMapAfter = -1;

		public override void OnUpdate() {
			if (_sayMapAfter >= 0 && Time.frameCount > _sayMapAfter) {
				_sayMapAfter = -1;
				if (!Navigation.HasFocus) Tts.Speak(ScreenName);
			}
			_modes.Tick();
			if (Camera.Active) {
				if (CameraTaken) Camera.Stop();
				else if (!CameraLocked) Camera.Tick(CameraRig);
			}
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
