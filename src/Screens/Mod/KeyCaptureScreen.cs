using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.Input;
using ATSAccessibility.Settings;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using UnityEngine.InputSystem;
using Time = UnityEngine.Time;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>The row of one action in the key list.</summary>
	internal static class KeyBindingNodes {
		/// <summary>"Navigate up, Up": Enter asks for a new key, Backspace offers to add a second key,
		/// clear or reset. Space says so and lists every combination.</summary>
		public static NodeVtable Row(BindingSetting setting) {
			var action = setting.Action;
			var row = GraphNodes.Dropdown(() => action.DisplayLabel, () => KeyHelp.Keys(action.Bindings),
				() => KeyCaptureScreen.Open(ScreenManager.Current, setting, add: false));
			row.ControlType = ControlTypes.KeyBinding;
			row.OnSecondary = () => Options(setting);
			row.OnDetails = Details.OfText(() => Loc.T("mod.keys.details", new { keys = action.BindingsDisplay }));
			return row;
		}

		private static void Options(BindingSetting setting) {
			var action = setting.Action;
			var list = ScreenManager.Current;
			ChoiceSubmenuScreen.Open(action.DisplayLabel,
				new List<string> { Loc.T("mod.keys.add"), Loc.T("mod.keys.clear"), Loc.T("mod.keys.reset") }, -1, i => {
					switch (i) {
						case 0: KeyCaptureScreen.Open(list, setting, add: true); break; // takes the options' place
						case 1:
							if (KeyRebinding.Essential(action)) Tts.Speak(Loc.T("mod.rebind.needed", new { action = action.DisplayLabel }), interrupt: true);
							else action.ClearBindings(); // the row is read again, with its new value
							break;
						case 2: Reset(setting); break;
					}
				});
		}

		// The default keys may have gone to another action meanwhile: they are taken back.
		private static void Reset(BindingSetting setting) {
			var action = setting.Action;
			var owners = setting.Defaults.ToDictionary(key => key, key => KeyRebinding.Owners(action, key));
			foreach (var pair in owners)
				foreach (var owner in pair.Value)
					if (KeyRebinding.IsLastKey(owner, pair.Key)) {
						Tts.Speak(Loc.T("mod.rebind.last", new { key = pair.Key.DisplayName, other = owner.DisplayLabel }), interrupt: true);
						return;
					}
			ModSettings.Batch(() => {
				foreach (var pair in owners)
					foreach (var owner in pair.Value)
						foreach (var b in owner.Bindings.Where(b => b.Chord == pair.Key.Chord).ToList()) owner.RemoveBinding(b);
				setting.ResetToDefault();
			});
		}
	}

	/// <summary>
	/// Waits for the key an action is to have. The mod's own keys stand down and the game's stay
	/// blocked, so any key can be pressed; Escape cancels. A key another action uses is refused once
	/// with that action's name; pressing it again takes it.
	/// </summary>
	internal sealed class KeyCaptureScreen: ModScreen {
		private readonly BindingSetting _setting;
		private readonly bool _add;
		private int _openFrame;
		private string _warned; // the clashing key the player has been told about

		private KeyCaptureScreen(BindingSetting setting, bool add) {
			_setting = setting;
			_add = add;
		}

		/// <summary>Open over <paramref name="host"/>, in place of any child it has.</summary>
		public static void Open(Screen host, BindingSetting setting, bool add) => host?.PushChild(new KeyCaptureScreen(setting, add));

		public override string Key => "mod.keycapture";
		public override string ScreenName => Loc.T("mod.rebind.prompt", new { action = _setting.Action.DisplayLabel });

		// Standing down this way, and not by capturing raw input, keeps the game from seeing the key.
		public override void OnPush() {
			_openFrame = Time.frameCount;
			InputManager.SuppressInput = true;
		}

		public override void OnPop() => InputManager.SuppressInput = false;

		public override void OnUpdate() {
			var keyboard = Keyboard.current;
			if (keyboard == null || Time.frameCount == _openFrame) return; // the Enter that opened this
			if (keyboard.escapeKey.wasPressedThisFrame) {
				Close();
				Say(Loc.T("mod.rebind.cancelled"));
				return;
			}
			foreach (var control in keyboard.allKeys) {
				if (!control.wasPressedThisFrame || !Bindable(control.keyCode)) continue;
				Pressed(new KeyboardBinding(control.keyCode, keyboard.ctrlKey.isPressed, keyboard.shiftKey.isPressed, keyboard.altKey.isPressed));
				return;
			}
		}

		private void Pressed(KeyboardBinding key) {
			var action = _setting.Action;
			if (KeyRebinding.TypesSearch(action, key)) {
				Say(Loc.T("mod.rebind.types", new { key = key.DisplayName }));
				return;
			}
			var owners = KeyRebinding.Owners(action, key);
			foreach (var owner in owners)
				if (KeyRebinding.IsLastKey(owner, key)) {
					Say(Loc.T("mod.rebind.last", new { key = key.DisplayName, other = owner.DisplayLabel }));
					return;
				}
			if (owners.Count > 0 && _warned != key.Chord) {
				_warned = key.Chord;
				Say(Loc.T("mod.rebind.taken", new { key = key.DisplayName, other = string.Join(", ", owners.Select(o => o.DisplayLabel)) }));
				return;
			}
			KeyRebinding.Apply(_setting, key, _add);
			Close(); // back on the row, which reads the action with its new keys
		}

		private static void Say(string text) => Tts.Speak(text, interrupt: true);

		private static bool Bindable(Key key)
			=> key > UnityEngine.InputSystem.Key.None && key <= UnityEngine.InputSystem.Key.OEM5
				&& !(key >= UnityEngine.InputSystem.Key.LeftShift && key <= UnityEngine.InputSystem.Key.RightMeta);
	}
}
