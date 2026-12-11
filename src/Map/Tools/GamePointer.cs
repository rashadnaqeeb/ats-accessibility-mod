using System;
using Eremite;
using Eremite.Services;
using HarmonyLib;
using UnityEngine;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// Stands the tile cursor in for the mouse while the keyboard drives one of the game's own
	/// map tools: placing a building, moving one.
	///
	/// The game runs those tools itself. A building being placed follows
	/// <c>GameInputService.PointerRoundedPosition</c> every frame and is put down when
	/// <c>InputService.IsWorldClicked</c> answers true on a spot the game accepts. There is no
	/// control to press, so the mod supplies the two things the mouse would: where the pointer is
	/// (the cursor's tile) and the click (the player's Space). Everything else, the checks, the
	/// cost, the sounds, the events the tutorial and the HUD listen to, stays the game's.
	///
	/// Two patches, on only while <see cref="Hold"/> is in force, removed in <see cref="Dispose"/>:
	/// - <c>GameInputService.UpdateGamePointer</c>: the pointer is the cursor's tile, and the
	///   game's own hover and click-to-open on the map are skipped, so the click cannot also open
	///   a panel.
	/// - <c>InputService.IsWorldClicked</c>: true for the pick button while a click is armed.
	/// </summary>
	internal static class GamePointer {
		private static Harmony _harmony;
		private static bool _patchFailed;
		private static int _clickUntil = -1;

		/// <summary>True while the cursor is the game's pointer.</summary>
		public static bool Held { get; private set; }

		/// <summary>True while an armed click has not yet run out.</summary>
		public static bool Clicking => Held && Time.frameCount <= _clickUntil;

		/// <summary>Make the cursor the game's pointer. False when the game could not be patched:
		/// the caller must then not start what needs it.</summary>
		public static bool Hold() {
			if (!Patch()) return false;
			Held = true;
			Sync();
			return true;
		}

		/// <summary>Give the pointer back to the mouse.</summary>
		public static void Release() {
			Held = false;
			_clickUntil = -1;
		}

		/// <summary>Arm one click of the pick button. The game's placing loop sees it on its next
		/// turn, which is later in this frame or in the next one; it runs out after that.</summary>
		public static void Click() {
			if (Held) _clickUntil = Time.frameCount + 1;
		}

		/// <summary>Drop an armed click (the game has acted on it).</summary>
		public static void Unclick() => _clickUntil = -1;

		/// <summary>Put the game's pointer on the cursor's tile now, without waiting for the game's
		/// next pointer update. For a call into the game that reads the pointer in the same frame
		/// the cursor moved.</summary>
		public static void Sync() {
			if (!Held || !SettlementMap.Loaded) return;
			if (GameMB.GameInputService is GameInputService input) Write(input);
		}

		private static void Write(GameInputService input) {
			var tile = SettlementMap.Cursor.Position;
			var centre = new Vector3(tile.x + 0.5f, 0f, tile.y + 0.5f);
			input.PointerPositionUnclamped.Value = centre;
			input.PointerPosition.Value = centre;
			input.PointerRoundedPosition.Value = new Vector3(tile.x, 0f, tile.y);
		}

		/// <summary>Install the patches without holding the pointer: the map cursor's stand-in for a
		/// resting mouse (<see cref="MapHover"/>) works through the same one. False when the game
		/// could not be patched.</summary>
		internal static bool EnsurePatched() => Patch();

		private static bool Patch() {
			if (_harmony != null) return true;
			if (_patchFailed) return false;
			// A fresh id per load, as in FocusMode: an old generation's unpatch never strips these.
			var harmony = new Harmony(Main.Guid + ".pointer." + Guid.NewGuid().ToString("N"));
			try {
				var self = typeof(GamePointer);
				harmony.Patch(AccessTools.Method(typeof(GameInputService), nameof(GameInputService.UpdateGamePointer)),
					prefix: new HarmonyMethod(self, nameof(PointerPrefix)));
				// Both overloads: the one without arguments calls the other, but a caller compiled
				// before the patch may have that call inlined.
				harmony.Patch(AccessTools.Method(typeof(InputService), nameof(InputService.IsWorldClicked), Type.EmptyTypes),
					postfix: new HarmonyMethod(self, nameof(ClickedPostfix)));
				harmony.Patch(AccessTools.Method(typeof(InputService), nameof(InputService.IsWorldClicked), new[] { typeof(int) }),
					postfix: new HarmonyMethod(self, nameof(ClickedButtonPostfix)));
			} catch (Exception e) {
				_patchFailed = true;
				Main.Log?.Error("[maptools] the game's pointer could not be patched; placement is off: " + e);
				try { harmony.UnpatchSelf(); } catch { }
				return false;
			}
			_harmony = harmony;
			return true;
		}

		// These run inside the game's per-frame loops, which one exception ends for good: they
		// never throw. On any failure the game keeps its own pointer.
		private static bool PointerPrefix(GameInputService __instance) {
			if (!Held) return Hover(__instance);
			try {
				if (!SettlementMap.Loaded || GameMB.MapService.Fields == null) return true;
				Write(__instance);
				return false;
			} catch (Exception e) {
				Fail(e);
				return true;
			}
		}

		// The cursor as the mouse resting on its tile (MapHover): the object there is the one the
		// game marks and outlines. Not while the game has an object of its own under focus (the
		// pointer over a building's name in a list).
		private static bool Hover(GameInputService input) {
			try {
				if (!MapHover.Driving(world: false) || !SettlementMap.Loaded || GameMB.MapService.Fields == null) return true;
				if (input.currentFocus != null) return true;
				input.MouseoverObject.Value = GameMB.MapService.GetObjectOn(SettlementMap.Cursor.Position);
				return false;
			} catch (Exception e) {
				if (!_failLogged) Main.Log?.Error("[maptools] the cursor's stand-in for the mouse failed: " + e);
				_failLogged = true;
				return true;
			}
		}

		private static void ClickedPostfix(ref bool __result) {
			if (Held && Time.frameCount <= _clickUntil) __result = true;
		}

		private static void ClickedButtonPostfix(int button, ref bool __result) {
			if (!Held || Time.frameCount > _clickUntil) return;
			try {
				if (button == Eremite.MB.ClientPrefsService.PickMouseButton.Value) __result = true;
			} catch (Exception e) {
				Fail(e);
			}
		}

		private static bool _failLogged;

		private static void Fail(Exception e) {
			Held = false;
			if (_failLogged) return;
			_failLogged = true;
			Main.Log?.Error("[maptools] pointer stand-in failed and let go: " + e);
		}

		/// <summary>The first of the map tools' registrations in a load.</summary>
		public static void Reset() {
			Release();
			_patchFailed = false;
			_failLogged = false;
		}

		public static void Dispose() {
			Release();
			try { _harmony?.UnpatchSelf(); } catch (Exception e) { Main.Log?.Error("[maptools] unpatch: " + e); }
			_harmony = null;
		}
	}
}
