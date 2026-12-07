using System;
using System.Collections.Generic;
using ATSAccessibility.Input;
using ATSAccessibility.Screens;
using Eremite;
using Eremite.Controller;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Map {
	/// <summary>
	/// The world map's shared parts and seams, the counterpart of <see cref="SettlementMap"/>: the
	/// hex cursor, the HUD's Tab stops, the map keys and the Enter handlers (see <c>docs/map.md</c>).
	/// </summary>
	public static class HexMap {
		/// <summary>The hex cursor.</summary>
		public static readonly HexCursor Cursor = new HexCursor();

		/// <summary>The HUD's Tab stops.</summary>
		public static readonly MapHud Hud = new MapHud();

		/// <summary>The active map mode. The world map has no mode keys of its own.</summary>
		public static readonly MapModes Modes = new MapModes();

		/// <summary>Where world map keys are registered.</summary>
		public static readonly MapKeys Keys = new MapKeys(InputCategory.WorldMap, null, Modes);

		internal static readonly CameraFollow Camera = new CameraFollow(planeXZ: false);

		/// <summary>The world map screen, once registered.</summary>
		public static Screens.Screen Screen { get; internal set; }

		/// <summary>True while the world map is loaded and its fields exist.</summary>
		public static bool Loaded {
			get {
				var controller = WorldController.Instance;
				return controller != null && controller.WorldServices != null && controller.WorldServices.Loaded
					&& WorldMB.WorldMapService.FieldsMap != null;
			}
		}

		/// <summary>True while the map has the keyboard: the world map screen is the focused screen
		/// and nothing in its HUD is focused.</summary>
		public static bool HasKeyboard
			=> Screen != null && ReferenceEquals(ScreenManager.Current, Screen) && !UI.Navigation.HasFocus
				&& !MB.PopupsService.AnyPopupActive();

		// ---- Enter on a hex ----

		private sealed class Handler {
			public int Order;
			public Func<HexInfo, bool> Run;
		}

		private static readonly List<Handler> _activators = new List<Handler>();

		/// <summary>Register what Enter does on some kind of hex. Handlers run in ascending
		/// <paramref name="order"/> until one answers true. The core's own runs last (order 1000)
		/// and does what a click on the hex does in the game.</summary>
		public static void AddActivator(int order, Func<HexInfo, bool> handler) {
			if (handler == null) throw new ArgumentNullException(nameof(handler));
			int at = _activators.Count;
			while (at > 0 && _activators[at - 1].Order > order) at--;
			_activators.Insert(at, new Handler { Order = order, Run = handler });
		}

		/// <summary>Enter on the cursor's hex.</summary>
		public static void Activate() {
			var hex = Cursor.Hex;
			if (hex == null) return;
			foreach (var handler in _activators.ToArray()) {
				try {
					if (handler.Run(hex)) return;
				} catch (Exception e) {
					Main.Log?.Error("[map] Enter handler threw: " + e);
					return;
				}
			}
		}

		// What a click on the hex does: the pointer raises OnFieldClicked, and the game's WorldMap
		// decides between the capital, an event, the embark screen and its failed-pick sound. When
		// it is going to refuse, the reason is spoken along with the game's sound.
		private static bool ClickField(HexInfo hex) {
			bool refused = !hex.Field.IsCapitalField() && !hex.HasEvent && !WorldMB.WorldMapService.CanBePicked(hex.Field);
			WorldMB.WorldBlackboardService.OnFieldClicked.OnNext(hex.Position);
			if (refused) Tts.Speak(HexReadout.Describe(hex), interrupt: true);
			return true;
		}

		// ---- the cursor's own keys ----

		/// <summary>The action keys of the cursor's own map keys.</summary>
		public static class Actions {
			public const string Up = "worldmap.cursor.up";
			public const string Down = "worldmap.cursor.down";
			public const string Left = "worldmap.cursor.left";
			public const string Right = "worldmap.cursor.right";
			public const string NorthWest = "worldmap.cursor.northWest";
			public const string NorthEast = "worldmap.cursor.northEast";
			public const string East = "worldmap.cursor.east";
			public const string SouthEast = "worldmap.cursor.southEast";
			public const string SouthWest = "worldmap.cursor.southWest";
			public const string West = "worldmap.cursor.west";
			public const string Home = "worldmap.cursor.home";
			public const string Details = "worldmap.hex.details";
			public const string Activate = "worldmap.hex.activate";
		}

		internal static void RegisterInput() {
			Reset(); // the first of the world map's registrations in a load

			Keys.Register(Actions.Up, "map.bind.hex.up", () => Cursor.StepVertical(up: true)).AddBinding(Key.UpArrow).Repeating();
			Keys.Register(Actions.Down, "map.bind.hex.down", () => Cursor.StepVertical(up: false)).AddBinding(Key.DownArrow).Repeating();
			Keys.Register(Actions.Left, "map.bind.hex.left", () => Cursor.Step(HexCursor.West)).AddBinding(Key.LeftArrow).Repeating();
			Keys.Register(Actions.Right, "map.bind.hex.right", () => Cursor.Step(HexCursor.East)).AddBinding(Key.RightArrow).Repeating();
			Keys.Register(Actions.NorthWest, "map.bind.hex.northWest", () => Cursor.Step(HexCursor.NorthWest)).AddBinding(Key.Q).Repeating();
			Keys.Register(Actions.NorthEast, "map.bind.hex.northEast", () => Cursor.Step(HexCursor.NorthEast)).AddBinding(Key.E).Repeating();
			Keys.Register(Actions.East, "map.bind.hex.east", () => Cursor.Step(HexCursor.East)).AddBinding(Key.D).Repeating();
			Keys.Register(Actions.SouthEast, "map.bind.hex.southEast", () => Cursor.Step(HexCursor.SouthEast)).AddBinding(Key.C).Repeating();
			Keys.Register(Actions.SouthWest, "map.bind.hex.southWest", () => Cursor.Step(HexCursor.SouthWest)).AddBinding(Key.Z).Repeating();
			Keys.Register(Actions.West, "map.bind.hex.west", () => Cursor.Step(HexCursor.West)).AddBinding(Key.A).Repeating();
			Keys.Register(Actions.Home, "map.bind.hex.home", Cursor.GoHome).AddBinding(Key.H, alt: true);
			// F1 stays free here: on the world map it is the tutorials list.
			Keys.Register(Actions.Details, "map.bind.hex.details", () => HexDetails.Open(Cursor.Hex)).AddBinding(Key.I);
			Keys.Register(Actions.Activate, "map.bind.hex.activate", Activate)
				.AddBinding(Key.Enter).AddBinding(Key.NumpadEnter);
		}

		internal static void RegisterScreens() {
			HexReadout.RegisterCorePieces();
			AddActivator(1000, ClickField);
		}

		private static void Reset() {
			Modes.Drop();
			Hud.Clear();
			Cursor.ClearListeners();
			Camera.Stop();
			HexReadout.Clear();
			_activators.Clear();
			Screen = null;
		}
	}
}
