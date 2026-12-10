using System;
using System.Collections.Generic;
using ATSAccessibility.Input;
using ATSAccessibility.Screens;
using Eremite;
using Eremite.Buildings;
using Eremite.Controller;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Map {
	/// <summary>
	/// The settlement map's shared parts, and the seams the HUD and the map tools build on (see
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
		public static MapScreen Screen { get; internal set; }

		/// <summary>True while a settlement is loaded and running (not while it is still loading).</summary>
		public static bool Loaded {
			get {
				var controller = GameController.Instance;
				return controller != null && GameController.IsGameActive
					&& controller.GameServices != null && controller.GameServices.Loaded;
			}
		}

		// ---- Enter on a tile ----

		private static readonly MapActivators<TileInfo> _activators = new MapActivators<TileInfo>();

		/// <summary>Register what Enter does on some kind of tile (a tree starts marking, a lake
		/// offers its fish). Handlers run in ascending <paramref name="order"/> until one answers
		/// true. The core's own handler runs last (order 1000) and does what a click on the tile
		/// does in the game: it picks the object, which opens its panel.</summary>
		public static void AddActivator(int order, Func<TileInfo, bool> handler) => _activators.Add(order, handler);

		/// <summary>Enter on the cursor's tile.</summary>
		public static void Activate() => _activators.Run(Cursor.Tile);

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
			// The game takes no clicks while its input is locked (a cutscene). During a tutorial and
			// with its tree marking tool on, a building cannot be picked, and the other objects can
			// but ignore it.
			if (!target.CanBePicked() || MB.InputService.IsLocked()
				|| MB.TutorialService.IsActive() || GameMB.ModeService.HarvestMode.Value) {
				// A tutorial's hold is the game's "Locked for now", as on a control.
				bool tutorial = MB.TutorialService.IsActive() && !MB.InputService.IsLocked();
				Speak(Loc.T(tutorial ? "common.press.tutorial_locked" : "map.activate.refused"));
				return true;
			}
			GameMB.GameInputService.Pick(target);
			return true;
		}

		// ---- details of a tile ----

		/// <summary>What the details key reads on a tile: the unrevealed glade under fog, else what
		/// stands on the tile, else the ground itself. The game's own live object, which the details
		/// renderers (src/UI/Tooltips) know how to read.</summary>
		public static object DetailsThing(TileInfo tile)
			=> tile == null ? null : tile.Hidden ? tile.HiddenGlade : (object)tile.Object ?? tile.Field;

		/// <summary>I on a tile: how what stands there is doing, spoken at once.</summary>
		public static void SayInfo(TileInfo tile) {
			if (tile != null && !UI.Tooltips.Details.SayQuick(DetailsThing(tile))) Speak(Loc.T("maptools.range.nothing"));
		}

		/// <summary>Shift+I on a tile: speak a one-line detail, or open the details reader over the map.</summary>
		public static void OpenDetails(TileInfo tile) {
			if (tile != null) UI.Tooltips.Details.Open(DetailsThing(tile));
		}

		/// <summary>F2 on a tile: how what stands there looks, else the land around it. Under fog, the
		/// mist and the glade's danger marker.</summary>
		public static void SayLook(TileInfo tile) {
			if (tile != null) Looks.Look.Say(new[] { DetailsThing(tile), GameMB.Biome });
		}

		// ---- placement: the build menu's way into the map ----

		private static Func<BuildingModel, bool> _placement;

		/// <summary>Set by the map tools: how placing a building starts. Answers false when the game
		/// refuses.</summary>
		public static void SetPlacementStarter(Func<BuildingModel, bool> start) => _placement = start;

		/// <summary>Called by the HUD's build menu when the player chooses a building: the keyboard
		/// goes back to the map and placement starts. False when nothing started.</summary>
		public static bool BeginPlacement(BuildingModel building) {
			if (!Loaded) return false;
			if (Screen != null && ReferenceEquals(ScreenManager.Current, Screen)) UI.Navigation.Blur();
			var start = _placement;
			return start != null && start(building);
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
			public const string Home = "settlement.cursor.home";
			public const string HomeWay = "settlement.cursor.homeWay";
			public const string Details = "settlement.tile.details";
			public const string Look = "settlement.tile.look";
			public const string Info = "settlement.tile.info";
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

			Keys.Register(Actions.Up, "map.bind.cursor.move", () => Cursor.Step(Vector2Int.up)).Fixed().AddBinding(Key.UpArrow).Repeating();
			Keys.Register(Actions.Down, "map.bind.cursor.move", () => Cursor.Step(Vector2Int.down)).Fixed().AddBinding(Key.DownArrow).Repeating();
			Keys.Register(Actions.Left, "map.bind.cursor.move", () => Cursor.Step(Vector2Int.left)).Fixed().AddBinding(Key.LeftArrow).Repeating();
			Keys.Register(Actions.Right, "map.bind.cursor.move", () => Cursor.Step(Vector2Int.right)).Fixed().AddBinding(Key.RightArrow).Repeating();
			Keys.Register(Actions.SkipUp, "map.bind.cursor.skip", () => Cursor.Skip(Vector2Int.up)).Fixed().AddBinding(Key.UpArrow, ctrl: true);
			Keys.Register(Actions.SkipDown, "map.bind.cursor.skip", () => Cursor.Skip(Vector2Int.down)).Fixed().AddBinding(Key.DownArrow, ctrl: true);
			Keys.Register(Actions.SkipLeft, "map.bind.cursor.skip", () => Cursor.Skip(Vector2Int.left)).Fixed().AddBinding(Key.LeftArrow, ctrl: true);
			Keys.Register(Actions.SkipRight, "map.bind.cursor.skip", () => Cursor.Skip(Vector2Int.right)).Fixed().AddBinding(Key.RightArrow, ctrl: true);

			Keys.Register(Actions.Coordinates, "map.bind.cursor.coordinates",
				() => { if (Loaded) Speak(Cursor.CoordinatesOf(Cursor.Position)); }).AddBinding(Key.K);
			Keys.Register(Actions.Home, "map.bind.cursor.home", () => Scanner.Scanners.Settlement.JumpCursor(Scanner.SettlementScan.Pos(TileCursor.Home()))).AddBinding(Key.H);
			Keys.Register(Actions.HomeWay, "map.bind.cursor.homeWay", () => Scanner.Scanners.Settlement.SayWay(Scanner.SettlementScan.Pos(TileCursor.Home()))).AddBinding(Key.H, alt: true);

			Keys.Register(Actions.Details, "map.bind.tile.details", () => OpenDetails(Cursor.Tile))
				.AddBinding(Key.I, shift: true);
			Keys.Register(Actions.Info, "map.bind.tile.info", () => SayInfo(Cursor.Tile)).AddBinding(Key.I);
			Keys.Register(Actions.Look, "common.bind.look", () => SayLook(Cursor.Tile)).AddBinding(Key.F2);
			Keys.Register(Actions.Activate, "map.bind.tile.activate", Activate)
				.AddBinding(Key.Enter).AddBinding(Key.NumpadEnter);

			Keys.Register(Actions.Pause, "map.bind.time.pause", GameClock.TogglePause).AddBinding(Key.Space);
			Keys.Register(Actions.Speed1, "map.bind.time.speed1", () => GameClock.SetSpeed(1)).HelpAs("map.bind.time.speed").AddBinding(Key.Digit1).AddBinding(Key.Numpad1);
			Keys.Register(Actions.Speed2, "map.bind.time.speed2", () => GameClock.SetSpeed(2)).HelpAs("map.bind.time.speed").AddBinding(Key.Digit2).AddBinding(Key.Numpad2);
			Keys.Register(Actions.Speed3, "map.bind.time.speed3", () => GameClock.SetSpeed(3)).HelpAs("map.bind.time.speed").AddBinding(Key.Digit3).AddBinding(Key.Numpad3);
			Keys.Register(Actions.Speed4, "map.bind.time.speed4", () => GameClock.SetSpeed(4)).HelpAs("map.bind.time.speed").AddBinding(Key.Digit4).AddBinding(Key.Numpad4);

			// Pause from inside panels and menus, where Space reads details and the settlement's own
			// keys are off.
			InputManager.Register(Actions.PauseAnywhere, "map.bind.time.pauseAnywhere", InputCategory.SettlementAnywhere,
				GameClock.TogglePause).AddBinding(Key.Space, alt: true);
		}

		internal static void RegisterScreens() {
			TileReadout.RegisterCorePieces();
			AddActivator(1000, PickObject);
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
			MapSettings.Reset();
			Screen = null;
		}
	}
}
