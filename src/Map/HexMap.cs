using System;
using ATSAccessibility.Input;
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

		/// <summary>True while the world map is loaded and its fields exist.</summary>
		public static bool Loaded {
			get {
				var controller = WorldController.Instance;
				return controller != null && controller.WorldServices != null && controller.WorldServices.Loaded
					&& WorldMB.WorldMapService.FieldsMap != null;
			}
		}

		// ---- Enter on a hex ----

		private static readonly MapActivators<HexInfo> _activators = new MapActivators<HexInfo>();

		/// <summary>Register what Enter does on some kind of hex. Handlers run in ascending
		/// <paramref name="order"/> until one answers true. The core's own runs last (order 1000)
		/// and does what a click on the hex does in the game.</summary>
		public static void AddActivator(int order, Func<HexInfo, bool> handler) => _activators.Add(order, handler);

		/// <summary>Enter on the cursor's hex.</summary>
		public static void Activate() => _activators.Run(Cursor.Hex);

		// What a click on the hex does: the pointer raises OnFieldClicked, and the game's WorldMap
		// decides between the capital, an event, the embark screen and its failed-pick sound. When
		// it is going to refuse, the reason is spoken along with the game's sound.
		private static bool ClickField(HexInfo hex) {
			// The game's pointer takes no clicks while its input is locked: the capital or embark
			// screen is up, the camera is zooming, the map is being regenerated.
			if (MB.InputService.IsLocked()) {
				Tts.Speak(Loc.T("map.hex.refused"), interrupt: true);
				return true;
			}
			string refusal = ClickRefusal(hex);
			WorldMB.WorldBlackboardService.OnFieldClicked.OnNext(hex.Position);
			if (refusal != null) Tts.Speak(refusal, interrupt: true);
			return true;
		}

		// What to say when the game is going to refuse a click on the hex, or null when it will not:
		// the branches of the game's WorldMap.FieldClicked, and for an event WorldEvent.CanBeClicked.
		private static string ClickRefusal(HexInfo hex) {
			var map = WorldMB.WorldMapService;
			if (hex.IsCapital) return null;
			if (!hex.HasEvent) return map.CanBePicked(hex.Field) ? null : HexReadout.WhyNotSettle(hex);
			if (!hex.Revealed) return HexReadout.Describe(hex);
			if (!map.CanReachEvent(hex.Field)) return Loc.T("map.hex.out_of_reach");
			return WorldMB.WorldCalendarService.IsStormAboutToCome() ? Loc.T("map.hex.refused.storm") : null;
		}

		/// <summary>I on a hex: the details of the game's field object, read by its renderer
		/// (src/UI/Tooltips), which follows the game's own hex tooltip.</summary>
		public static void SayInfo(HexInfo hex) {
			if (hex != null && !UI.Tooltips.Details.SayQuick(hex.Field)) Tts.Speak(Loc.T("common.nav.no_details"), interrupt: true);
		}

		/// <summary>Shift+I on a hex: its details page.</summary>
		public static void OpenDetails(HexInfo hex) {
			if (hex != null) UI.Tooltips.Details.Open(hex.Field);
		}

		/// <summary>F2 on a hex: how what stands there and the land look.</summary>
		public static void SayLook(HexInfo hex) {
			if (hex != null) Looks.Look.Say(new object[] { hex.Field });
		}

		// ---- the cursor's own keys ----

		/// <summary>The action keys of the cursor's own map keys.</summary>
		public static class Actions {
			public const string NorthWest = "worldmap.cursor.northWest";
			public const string North = "worldmap.cursor.north";
			public const string NorthEast = "worldmap.cursor.northEast";
			public const string SouthWest = "worldmap.cursor.southWest";
			public const string South = "worldmap.cursor.south";
			public const string SouthEast = "worldmap.cursor.southEast";
			public const string Here = "worldmap.cursor.here";
			public const string Home = "worldmap.cursor.home";
			public const string HomeWay = "worldmap.cursor.homeWay";
			public const string Coordinates = "worldmap.cursor.coordinates";
			public const string ToggleCoordinates = "worldmap.cursor.toggleCoordinates";
			public const string Details = "worldmap.hex.details";
			public const string Look = "worldmap.hex.look";
			public const string Info = "worldmap.hex.info";
			public const string Activate = "worldmap.hex.activate";
		}

		internal static void RegisterInput() {
			Reset(); // the first of the world map's registrations in a load

			// The six steps, laid out on the keyboard as the hexes lie on the screen (flat-topped):
			// Q W E above, Z X C below, and the numpad the same way. The arrows do not move the
			// cursor. Which neighbour each direction is, is HexMath.Steps.
			Direction(HexMath.NW, Actions.NorthWest, "map.bind.hex.northWest", Key.Q, Key.Numpad7);
			Direction(HexMath.N, Actions.North, "map.bind.hex.north", Key.W, Key.Numpad8);
			Direction(HexMath.NE, Actions.NorthEast, "map.bind.hex.northEast", Key.E, Key.Numpad9);
			Direction(HexMath.SW, Actions.SouthWest, "map.bind.hex.southWest", Key.Z, Key.Numpad1);
			Direction(HexMath.S, Actions.South, "map.bind.hex.south", Key.X, Key.Numpad2);
			Direction(HexMath.SE, Actions.SouthEast, "map.bind.hex.southEast", Key.C, Key.Numpad3);

			// The middle of the numpad cluster reads the hex the cursor is on.
			Keys.Register(Actions.Here, "map.bind.hex.here", Cursor.Announce).AddBinding(Key.Numpad5);
			Keys.Register(Actions.Home, "map.bind.hex.home", Cursor.GoHome).AddBinding(Key.H);
			Keys.Register(Actions.HomeWay, "map.bind.hex.homeWay", Cursor.AnnounceHome).AddBinding(Key.H, alt: true);
			Keys.Register(Actions.Coordinates, "map.bind.hex.coordinates", Cursor.AnnouncePosition).AddBinding(Key.K);
			Keys.Register(Actions.ToggleCoordinates, "map.bind.hex.toggleCoordinates", MapSettings.ToggleCoordinates).AddBinding(Key.K, ctrl: true);
			Keys.Register(Actions.Details, "map.bind.hex.details", () => OpenDetails(Cursor.Hex)).AddBinding(Key.I, shift: true);
			Keys.Register(Actions.Info, "map.bind.hex.info", () => SayInfo(Cursor.Hex)).AddBinding(Key.I);
			Keys.Register(Actions.Look, "common.bind.look", () => SayLook(Cursor.Hex)).AddBinding(Key.F2);
			Keys.Register(Actions.Activate, "map.bind.hex.activate", Activate)
				.AddBinding(Key.Enter).AddBinding(Key.NumpadEnter);
		}

		private static void Direction(int direction, string key, string labelKey, Key letter, Key numpad)
			=> Keys.Register(key, labelKey, () => Cursor.Step(direction)).AddBinding(letter).AddBinding(numpad).Repeating();

		internal static void RegisterScreens() {
			HexReadout.RegisterCorePieces();
			AddActivator(1000, ClickField);
		}

		private static void Reset() {
			Modes.Drop();
			Hud.Clear();
			Camera.Stop();
			HexReadout.Clear();
			_activators.Clear();
		}
	}
}
