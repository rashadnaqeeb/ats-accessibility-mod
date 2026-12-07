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

		private bool _arriving;        // the next focus is the first since the map appeared
		private int _escapeFrame = -1; // the frame an Escape was used here, or focus came back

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

		/// <summary>The game's live camera rig for this map, or null.</summary>
		protected abstract Transform CameraRig { get; }

		protected abstract CameraFollow Camera { get; }

		/// <summary>Declared instead of the HUD while no stop is registered.</summary>
		protected abstract void BuildPlaceholder(GraphBuilder b);

		private bool IsCurrent => ReferenceEquals(ScreenManager.Current, this);

		public override IReadOnlyList<InputCategory> InputCategories
			=> !IsCurrent ? Covered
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
					_escapeFrame = Time.frameCount;
					_modes.HandleCancel();
				});
		}

		private void ToMap() {
			_escapeFrame = Time.frameCount;
			Navigation.Blur();
			Tts.Speak(ScreenName, interrupt: true);
		}

		// The game keeps Escape (its menu, closing its own panels) while the bare map has the
		// keyboard. Not in a frame where Escape already did something here or on the screen that
		// just closed: the game polls the same key press later in that frame.
		public override bool AllowsGameAction(string actionName)
			=> actionName == GameCancel
				&& !Navigation.HasFocus
				&& !_modes.Active
				&& Time.frameCount != _escapeFrame;

		public override void Build(GraphBuilder b) {
			if (_hud.Count > 0) _hud.Build(b);
			else BuildPlaceholder(b);
		}

		public override void OnPush() => _arriving = true;

		public override void OnFocus() {
			_escapeFrame = Time.frameCount;
			Tts.Speak(_arriving ? ArrivalName : ScreenName);
			_arriving = false;
		}

		public override void OnUpdate() {
			_modes.Tick();
			Camera.Tick(CameraRig);
		}

		public override void OnPop() {
			// The map is gone: its mode and the camera glide go with it.
			_modes.Drop();
			Camera.Stop();
		}
	}
}
