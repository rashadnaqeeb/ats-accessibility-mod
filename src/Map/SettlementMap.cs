using System;
using System.Collections.Generic;
using ATSAccessibility.Input;
using ATSAccessibility.Screens;
using ATSAccessibility.Settings;
using Eremite;
using Eremite.Buildings;
using Eremite.Controller;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Map {
	/// <summary>
	/// The settlement map's shared parts, and the seams the settlement threads build on (see
	/// <c>docs/map.md</c>): the tile cursor, the HUD's Tab stops, map modes, map keys, the Enter
	/// handlers and how the build menu starts a placement.
	///
	/// Everything registered here is registered at load, from an area's RegisterInput (keys) or
	/// RegisterScreens (the rest), and is forgotten when the module loads again.
	/// </summary>
	public static class SettlementMap {
		/// <summary>The tile cursor.</summary>
		public static readonly TileCursor Cursor = new TileCursor();

		/// <summary>The HUD's Tab stops.</summary>
		public static readonly MapHud Hud = new MapHud();

		/// <summary>The active map mode, and how one starts and ends.</summary>
		public static readonly MapModes Modes = new MapModes();

		/// <summary>Where map keys and mode keys are registered.</summary>
		public static readonly MapKeys Keys = new MapKeys(InputCategory.Settlement, InputCategory.Placement, Modes);

		internal static readonly CameraFollow Camera = new CameraFollow(planeXZ: true);

		/// <summary>The settlement screen, once registered.</summary>
		public static Screens.Screen Screen { get; internal set; }

		/// <summary>True while a settlement is loaded and running (not while it is still loading).</summary>
		public static bool Loaded {
			get {
				var controller = GameController.Instance;
				return controller != null && GameController.IsGameActive
					&& controller.GameServices != null && controller.GameServices.Loaded;
			}
		}

		/// <summary>True while the map has the keyboard: the settlement screen is the focused screen
		/// nothing in its HUD is focused and no popup of the game's is open. Map keys are live exactly then.</summary>
		public static bool HasKeyboard
			=> Screen != null && ReferenceEquals(ScreenManager.Current, Screen) && !UI.Navigation.HasFocus
				&& !MB.PopupsService.AnyPopupActive();

		// ---- settings ----

		private static BoolSetting _coordinates;

		/// <summary>Whether every tile readout ends with the tile's coordinates (Alt+K).</summary>
		public static bool SpeakCoordinates => _coordinates != null && _coordinates.Value;

		internal static void RegisterSettings() {
			var category = new CategorySetting("map", "map.settings", localizationKey: "map.settings");
			_coordinates = new BoolSetting("coordinates", "map.settings.coordinates", false, "map.settings.coordinates");
			category.Add(_coordinates);
			ModSettings.Root.Add(category);
		}

		// ---- Enter on a tile ----

		private sealed class Handler {
			public int Order;
			public Func<TileInfo, bool> Run;
		}

		private static readonly List<Handler> _activators = new List<Handler>();

		/// <summary>Register what Enter does on some kind of tile (a tree starts marking, a lake
		/// offers its fish). Handlers run in ascending <paramref name="order"/> until one answers
		/// true. The core's own handler runs last (order 1000) and does what a click on the tile
		/// does in the game: it picks the object, which opens its panel.</summary>
		public static void AddActivator(int order, Func<TileInfo, bool> handler) {
			if (handler == null) throw new ArgumentNullException(nameof(handler));
			int at = _activators.Count;
			while (at > 0 && _activators[at - 1].Order > order) at--;
			_activators.Insert(at, new Handler { Order = order, Run = handler });
		}

		/// <summary>Enter on the cursor's tile.</summary>
		public static void Activate() {
			var tile = Cursor.Tile;
			if (tile == null) return;
			foreach (var handler in _activators.ToArray()) {
				try {
					if (handler.Run(tile)) return;
				} catch (Exception e) {
					Main.Log?.Error("[map] Enter handler threw: " + e);
					return;
				}
			}
		}

		// What a left click on the tile does (GameInputService.PickTarget): pick the object when it
		// lets itself be picked. The object's own Pick opens its panel.
		private static bool PickObject(TileInfo tile) {
			if (tile.Hidden) {
				Speak(TileReadout.Describe(tile));
				return true;
			}
			var target = tile.Object;
			if (target == null || (!(target is Building) && !target.CanBePicked())) {
				Speak(Loc.T("map.activate.nothing"));
				return true;
			}
			if (!target.CanBePicked()) {
				Speak(Loc.T("map.activate.refused"));
				return true;
			}
			GameMB.GameInputService.Pick(target);
			return true;
		}

		// ---- placement: the build menu's way into the map ----

		private static Func<BuildingModel, bool> _placement;

		/// <summary>Set by the thread that owns placement: start placing a building, usually by
		/// entering a <see cref="MapMode"/>. Answer false when the game refuses.</summary>
		public static void SetPlacementStarter(Func<BuildingModel, bool> start) => _placement = start;

		/// <summary>Called by the HUD's build menu when the player chooses a building: the keyboard
		/// goes back to the map and placement starts. False when nothing started.</summary>
		public static bool BeginPlacement(BuildingModel building) {
			if (!Loaded) return false;
			if (Screen != null && ReferenceEquals(ScreenManager.Current, Screen)) UI.Navigation.Blur();
			var start = _placement;
			if (start == null) {
				Modes.Enter(new PlaceholderMode(building));
				return true;
			}
			return start(building);
		}

		// ---- the cursor's own keys ----

		/// <summary>The action keys of the cursor's own map keys, for a mode's
		/// <see cref="MapMode.OnKey"/>.</summary>
		public static class Actions {
			public const string Up = "settlement.cursor.up";
			public const string Down = "settlement.cursor.down";
			public const string Left = "settlement.cursor.left";
			public const string Right = "settlement.cursor.right";
			public const string SkipUp = "settlement.cursor.skipUp";
			public const string SkipDown = "settlement.cursor.skipDown";
			public const string SkipLeft = "settlement.cursor.skipLeft";
			public const string SkipRight = "settlement.cursor.skipRight";
			public const string Coordinates = "settlement.cursor.coordinates";
			public const string ToggleCoordinates = "settlement.cursor.toggleCoordinates";
			public const string Home = "settlement.cursor.home";
			public const string Details = "settlement.tile.details";
			public const string Activate = "settlement.tile.activate";
			public const string Pause = "settlement.time.pause";
			public const string Speed1 = "settlement.time.speed1";
			public const string Speed2 = "settlement.time.speed2";
			public const string Speed3 = "settlement.time.speed3";
			public const string Speed4 = "settlement.time.speed4";
			/// <summary>Alt+Space: pause from anywhere in a settlement, panels and popups included.</summary>
			public const string PauseAnywhere = "settlement.time.pauseAnywhere";
		}

		internal static void RegisterInput() {
			Reset(); // the first of the map's registrations in a load

			Keys.Register(Actions.Up, "map.bind.cursor.up", () => Cursor.Step(Vector2Int.up)).AddBinding(Key.UpArrow).Repeating();
			Keys.Register(Actions.Down, "map.bind.cursor.down", () => Cursor.Step(Vector2Int.down)).AddBinding(Key.DownArrow).Repeating();
			Keys.Register(Actions.Left, "map.bind.cursor.left", () => Cursor.Step(Vector2Int.left)).AddBinding(Key.LeftArrow).Repeating();
			Keys.Register(Actions.Right, "map.bind.cursor.right", () => Cursor.Step(Vector2Int.right)).AddBinding(Key.RightArrow).Repeating();
			Keys.Register(Actions.SkipUp, "map.bind.cursor.skipUp", () => Cursor.Skip(Vector2Int.up)).AddBinding(Key.UpArrow, ctrl: true);
			Keys.Register(Actions.SkipDown, "map.bind.cursor.skipDown", () => Cursor.Skip(Vector2Int.down)).AddBinding(Key.DownArrow, ctrl: true);
			Keys.Register(Actions.SkipLeft, "map.bind.cursor.skipLeft", () => Cursor.Skip(Vector2Int.left)).AddBinding(Key.LeftArrow, ctrl: true);
			Keys.Register(Actions.SkipRight, "map.bind.cursor.skipRight", () => Cursor.Skip(Vector2Int.right)).AddBinding(Key.RightArrow, ctrl: true);

			Keys.Register(Actions.Coordinates, "map.bind.cursor.coordinates",
				() => { if (Loaded) Speak(Cursor.CoordinatesOf(Cursor.Position)); }).AddBinding(Key.K);
			Keys.Register(Actions.ToggleCoordinates, "map.bind.cursor.toggleCoordinates", ToggleCoordinates).AddBinding(Key.K, alt: true);
			Keys.Register(Actions.Home, "map.bind.cursor.home", Cursor.GoHome).AddBinding(Key.H, alt: true);

			Keys.Register(Actions.Details, "map.bind.tile.details", () => TileDetails.Open(Cursor.Tile))
				.AddBinding(Key.I).AddBinding(Key.F1);
			Keys.Register(Actions.Activate, "map.bind.tile.activate", Activate)
				.AddBinding(Key.Enter).AddBinding(Key.NumpadEnter);

			Keys.Register(Actions.Pause, "map.bind.time.pause", GameClock.TogglePause).AddBinding(Key.Space);
			Keys.Register(Actions.Speed1, "map.bind.time.speed1", () => GameClock.SetSpeed(1)).AddBinding(Key.Digit1).AddBinding(Key.Numpad1);
			Keys.Register(Actions.Speed2, "map.bind.time.speed2", () => GameClock.SetSpeed(2)).AddBinding(Key.Digit2).AddBinding(Key.Numpad2);
			Keys.Register(Actions.Speed3, "map.bind.time.speed3", () => GameClock.SetSpeed(3)).AddBinding(Key.Digit3).AddBinding(Key.Numpad3);
			Keys.Register(Actions.Speed4, "map.bind.time.speed4", () => GameClock.SetSpeed(4)).AddBinding(Key.Digit4).AddBinding(Key.Numpad4);

			// Pause from inside panels and menus, where Space reads details. Global, because the
			// settlement's own keys are off while anything covers the map; it stands down with focus
			// mode off, when the game's own pause key is live.
			InputManager.Register(Actions.PauseAnywhere, "map.bind.time.pauseAnywhere", InputCategory.Global,
				() => { if (FocusMode.Active && Loaded) GameClock.TogglePause(); }).AddBinding(Key.Space, alt: true);
		}

		internal static void RegisterScreens() {
			TileReadout.RegisterCorePieces();
			AddActivator(1000, PickObject);
		}

		private static void ToggleCoordinates() {
			if (_coordinates == null) return;
			_coordinates.Set(!_coordinates.Value);
			Speak(Loc.T(_coordinates.Value ? "map.cursor.coordinates.on" : "map.cursor.coordinates.off"));
		}

		internal static void Speak(string text) => Tts.Speak(text, interrupt: true);

		// Forget every registration and the state of the last load. The module can be loaded again
		// on this same assembly (a rolled back reload), so nothing may survive in these statics.
		private static void Reset() {
			Modes.Drop();
			Hud.Clear();
			Cursor.ClearListeners();
			Camera.Stop();
			TileReadout.Clear();
			_activators.Clear();
			_placement = null;
			_coordinates = null;
			Screen = null;
		}
	}
}
