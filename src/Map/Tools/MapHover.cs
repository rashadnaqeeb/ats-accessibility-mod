using System;
using Eremite;
using Eremite.Services.World;
using Eremite.WorldMap;
using Eremite.WorldMap.Controllers;
using HarmonyLib;
using UnityEngine;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// Shows the game the map cursor as the mouse resting on its tile, for a sighted onlooker:
	/// on the settlement map the marker and outline the game puts on the object under the
	/// pointer, on the world map the pointer's frame on the hex, the hex highlight, the path to it
	/// and its tooltip. The game's own pointer sound on the world map stays quiet: the cursor has
	/// its footsteps.
	///
	/// Only while the map has the keyboard and the mouse is still. The cursor takes over each time
	/// it moves; the mouse takes back over when it moves or clicks, until the cursor's next move.
	///
	/// The settlement's half is a branch of <see cref="GamePointer"/>'s patch of the game's pointer
	/// update. The world map's is a prefix on its own pointer update, here, with a Harmony id per
	/// load, removed in <see cref="Dispose"/>. Both skip the game's update while they stand in, and
	/// never throw: on any failure the game keeps its own pointer.
	/// </summary>
	internal static class MapHover {
		// How far, in pixels, the mouse may drift before it is taken to have moved.
		private const float MouseMoved = 4f;
		// How long past each frame the world map's pointer sound is held off.
		private const float HushFor = 0.1f;
		private const float PointerSearchEvery = 5f;

		private static object _place;   // the cursor's tile or hex when last seen
		private static MapScreen _screen;
		private static bool _world;
		private static Vector2 _mouseAt;
		private static bool _driving;

		private static Harmony _harmony;
		private static bool _patchFailed;
		private static WorldMapPointer _pointer;
		private static float _pointerSearchAt;

		/// <summary>Every frame a map screen is the focused one, with the cursor's place.</summary>
		public static void Tick(MapScreen screen, object place, bool world) {
			if (!FocusMode.Active || place == null) {
				_driving = false;
				return;
			}
			if (world) Patch();
			else GamePointer.EnsurePatched();
			Vector2 mouse = Mouse();
			if (!ReferenceEquals(screen, _screen) || !Equals(place, _place)) {
				_screen = screen;
				_world = world;
				_place = place;
				_mouseAt = mouse;
				_driving = true;
			} else if ((mouse - _mouseAt).sqrMagnitude > MouseMoved * MouseMoved || Clicked()) {
				_driving = false;
			}
		}

		/// <summary>True while the game should take the cursor for the mouse on that map: it has the
		/// keyboard, and the mouse has neither moved nor clicked since the cursor last moved.</summary>
		public static bool Driving(bool world) {
			if (!_driving || _world != world || _screen == null || !_screen.MapHasKeyboard) return false;
			if (Clicked()) {
				_driving = false; // a click is the mouse's, wherever it rests
				return false;
			}
			return true;
		}

		private static Vector2 Mouse() {
			var mouse = UnityEngine.InputSystem.Mouse.current;
			return mouse != null ? mouse.position.ReadValue() : Vector2.zero;
		}

		private static bool Clicked() {
			var mouse = UnityEngine.InputSystem.Mouse.current;
			return mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame
				|| mouse.middleButton.wasPressedThisFrame);
		}

		// ---- the world map ----

		private static void Patch() {
			if (_harmony != null || _patchFailed) return;
			// A fresh id per load, as in FocusMode: an old generation's unpatch never strips these.
			var harmony = new Harmony(Main.Guid + ".hover." + Guid.NewGuid().ToString("N"));
			try {
				harmony.Patch(AccessTools.Method(typeof(WorldInputService), nameof(WorldInputService.UpdateGamePointer)),
					prefix: new HarmonyMethod(typeof(MapHover), nameof(WorldPrefix)));
			} catch (Exception e) {
				_patchFailed = true;
				Main.Log?.Error("[maptools] the world map's pointer could not be patched; the cursor will not show: " + e);
				try { harmony.UnpatchSelf(); } catch { }
				return;
			}
			_harmony = harmony;
		}

		private static bool WorldPrefix(WorldInputService __instance) {
			try {
				if (!Driving(world: true) || MB.InputService.IsLocked() || !HexMap.Loaded) return true;
				__instance.PointerPosition.Value = HexMap.Cursor.Position.CubicToWorld();
				Hush();
				return false;
			} catch (Exception e) {
				Fail(e);
				return true;
			}
		}

		// The game's pointer plays a sound on every new hex, held off for a moment after each; the
		// moment is kept running while the cursor stands in.
		private static void Hush() {
			if (_pointer == null && Time.unscaledTime >= _pointerSearchAt) {
				_pointer = UnityEngine.Object.FindObjectOfType<WorldMapPointer>();
				_pointerSearchAt = Time.unscaledTime + PointerSearchEvery;
			}
			if (_pointer != null) _pointer.lastSoundTime = Time.unscaledTime + HushFor;
		}

		private static bool _failLogged;

		private static void Fail(Exception e) {
			_driving = false;
			if (_failLogged) return;
			_failLogged = true;
			Main.Log?.Error("[maptools] the cursor's stand-in for the mouse failed: " + e);
		}

		public static void Dispose() {
			_driving = false;
			_screen = null;
			_pointer = null;
			try { _harmony?.UnpatchSelf(); } catch (Exception e) { Main.Log?.Error("[maptools] unpatch: " + e); }
			_harmony = null;
			_patchFailed = false;
			_failLogged = false;
		}
	}
}
