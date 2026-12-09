using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite;
using Eremite.Buildings.UI;
using Eremite.MenuGenerator;
using Eremite.Narration.UI;
using Eremite.Services;
using Eremite.View.Popups.GameMenu;
using Eremite.View.UI;
using UnityEngine;

namespace ATSAccessibility.Screens.Common {
	/// <summary>
	/// The game's options popup. Three Tab stops: the tabs (General, Gameplay, Alerts, Key
	/// Bindings, Twitch), the shown tab's page, and the popup's own buttons (Close, Reset, Skip
	/// tutorial).
	///
	/// The pages hold about 130 controls laid out as rows of a label and one control under section
	/// headers, so the page is read from the live popup (<see cref="ViewReader"/>): each section as
	/// a group that Right opens, each row as its control named by the row's label. The rows that are not one plain
	/// control are declared here: key binding rows, the building shortcut rows, the hauler
	/// priorities, the fuel list, the narrator's gender, the frame rate slider with its counter.
	///
	/// Every change is made on the live control, so the game's own listeners save the preference.
	/// Changing a key opens the game's own prompt (<see cref="KeyBindingPromptScreen"/>).
	/// </summary>
	public sealed class OptionsScreen: PopupScreen<OptionsPopup> {
		public OptionsScreen() : base(titleKey: "common.options.title", close: p => p.buttonsContent.activeInHierarchy ? p.closeButton : p.twitchCloseButton) { }

		protected override void Build(GraphBuilder b, OptionsPopup popup) {
			var tabs = popup.GetComponentInChildren<TabsPanel>(false);
			TabsButton shown = null;
			if (tabs != null) {
				b.BeginStop("tabs").PushContext(Loc.T("common.options.tabs"), Loc.T("common.role.list"));
				foreach (var tab in tabs.buttons) {
					if (!GraphBuilderControls.Shown(tab)) continue;
					b.Tab(tab);
					if (tab.content != null && tab.content.activeSelf) {
						shown = tab;
						b.SetStart(ControlNodes.Id(tab));
					}
				}
				b.PopContext();
			}

			if (shown != null) {
				b.BeginStop("page");
				Page(b, popup).Read(shown.content.transform);
			}

			b.BeginStop("buttons");
			b.Button(popup.closeButton);
			b.Button(popup.twitchCloseButton);
			b.Button(popup.resetButton);
			b.Button(popup.tutorialSkipButton);
		}

		private ViewReader Page(GraphBuilder b, OptionsPopup popup) {
			var service = MB.InputService;
			var reader = Reader(b, popup)
				.Headings(groups: true)
				.Skip(popup.closeButton, popup.twitchCloseButton, popup.resetButton, popup.tutorialSkipButton, popup.maxFPSCounter)
				// The graphics card row is a label and a value: one line.
				.At(popup.gpuText.transform.parent, () => b.Line("options:gpu", () => Spoken.Texts(popup.gpuText.transform.parent)).WithControlDetails(popup.gpuText.transform.parent))
				// The frame rate limit shows its number in a counter beside the slider.
				.Use(popup.maxFPSSlider, ControlNodes.Slider(popup.maxFPSSlider, null, () => popup.maxFPSCounter.text))
				.Use(popup.menuSkinDropdown, ControlNodes.Dropdown(popup.menuSkinDropdown, look: index => Background(popup, index)))
				// A key: its action, then the key bound to it. Enter opens the game's prompt.
				.On<KeyBindingSlot>(slot => b.Button(slot.button, () => slot.label.text).WithValue(() => slot.current.text))
				.On<MouseBindingSlot>(slot => b.Dropdown(slot.dropdown, () => slot.label.text))
				// A building shortcut: which building, and beside it (Right) the key that places it.
				.On<BuildingKeyBindingSlot>(slot => {
					object args = new { name = service.GetShortcutLabel(slot.action), number = slot.index + 1 };
					b.StartRow("shortcuts"); // one key for all these rows: Up and Down keep the column
					b.Dropdown(slot.dropdown, () => Loc.T("common.options.shortcut.building", args));
					b.Button(slot.button, () => Loc.T("common.options.shortcut.key", args)).WithValue(() => slot.currentKeyText.text);
					b.EndRow();
				});
			if (ATSAccessibility.UI.Tooltips.GameData.Has("Eremite.Buildings.UI.HaulersPrioritySlot")) Haulers(reader, b);
			return reader
				.On<AllowedFuelToggle>(slot => b.Toggle(slot.toggle, () => slot.label.text))
				.On<OptionsGenderPicker>(picker => Relation(b, picker));
		}

		// Hauling priorities: not in the demo's older game (GameData.Has).
		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
		private static void Haulers(ViewReader reader, GraphBuilder b)
			=> reader.On<HaulersPrioritySlot>(slot => b.Add(slot.input, () => BuildingsService.StorageLayout.Priority(slot)));

		// The main menu's background behind an option: Automatic, Random, then the unlocked ones.
		// What Random gives is known only while it is on show.
		private static object Background(OptionsPopup popup, int index) {
			if (index == 0) return ((MenuService)MB.MenuService).GetAutomaticSkin();
			if (index == 1) return popup.menuSkinDropdown.value == 1 ? Object.FindObjectOfType<MenuMapGenerator>() : null;
			return popup.unlockedMenuSkins[index - 2];
		}

		// How the narrator (Aunt Lori) addresses the player: one line with the row's own label and
		// the pick ("Relation to Aunt Lori, Nephew"), Enter a list of the game's two buttons. The
		// picker is the whole row, label included, so the label is read here.
		private static void Relation(GraphBuilder b, OptionsGenderPicker picker) {
			var slots = new System.Collections.Generic.List<GenderPickSlot>();
			foreach (var slot in picker.slots)
				if (GraphBuilderControls.Shown(slot)) slots.Add(slot);
			if (slots.Count == 0) return;
			TMPro.TMP_Text label = null;
			foreach (var text in picker.GetComponentsInChildren<TMPro.TMP_Text>(false))
				if (text.GetComponentInParent<GenderPickSlot>() == null) { label = text; break; }
			System.Func<string> name = () => label != null && !string.IsNullOrWhiteSpace(label.text) ? label.text.Trim() : Loc.T("common.options.relation");
			System.Func<GenderPickSlot, string> option = slot => {
				var text = slot.GetComponentInChildren<TMPro.TMP_Text>(true);
				return text != null && !string.IsNullOrWhiteSpace(text.text) ? text.text.Trim() : Loc.T("common.options.gender", new { number = slot.gender + 1 });
			};
			System.Func<int> picked = () => slots.FindIndex(slot => slot.gender == MB.MetaStateService.Narration.handType);
			b.AddItem(ControlNodes.Id(picker), GraphNodes.Dropdown(name,
				() => picked() >= 0 ? option(slots[picked()]) : Loc.T("common.value.blank"),
				() => ChoiceSubmenuScreen.Open(name(), slots.ConvertAll(slot => option(slot)), picked(), i => {
					if (!Press.Left(slots[i].button)) ControlNodes.Refuse();
				})));
		}
	}

	/// <summary>
	/// The game's "press a key" prompt, shown over the options popup while a key is being changed.
	/// The game takes the next key from any device as the new binding, so the mod reads no keys
	/// while it is up. The prompt's text is spoken when it opens.
	///
	/// The game offers no key to cancel, only a Cancel button for the mouse, and would take Escape
	/// as the new binding (it settles on a key a fifth of a second after it is pressed). So Escape
	/// presses the prompt's Cancel button within that time. The game's rebinding swallows the key
	/// event before the keyboard's state shows it, so the screen listens to the Input System's raw
	/// events for as long as it is on the stack, and to nothing else.
	/// </summary>
	public sealed class KeyBindingPromptScreen: ViewScreen<KeyBindingPrompt> {
		private readonly System.Action<UnityEngine.InputSystem.LowLevel.InputEventPtr, UnityEngine.InputSystem.InputDevice> _onEvent;
		private bool _escape;

		public KeyBindingPromptScreen() {
			_onEvent = OnEvent;
		}

		public override int Layer => Layers.Overlay;
		public override bool CapturesRawInput => true;

		// The prompt lives inside the options popup, so it is only looked for while that is up.
		protected override KeyBindingPrompt Locate() {
			foreach (var popup in PopupScreens.Shown)
				if (popup is OptionsPopup options) return options.GetComponentInChildren<KeyBindingPrompt>(true);
			return null;
		}

		protected override bool IsShown(KeyBindingPrompt prompt) => prompt.gameObject.activeInHierarchy;

		protected override string Title(KeyBindingPrompt prompt)
			=> Loc.T("common.options.keyprompt", new { prompt = prompt.desc.text, escape = Input.KeyboardBinding.KeyName(UnityEngine.InputSystem.Key.Escape) });

		protected override void Build(GraphBuilder b, KeyBindingPrompt prompt) { }

		public override void OnPush() {
			_escape = false;
			UnityEngine.InputSystem.InputSystem.onEvent += _onEvent;
		}

		// Also runs when the module unloads: the manager pops every screen.
		public override void OnPop() {
			UnityEngine.InputSystem.InputSystem.onEvent -= _onEvent;
			_escape = false;
		}

		// Called inside the Input System's update, so it only notes the key; the click is sent from
		// the screen's own update, later in the same frame.
		private void OnEvent(UnityEngine.InputSystem.LowLevel.InputEventPtr eventPtr, UnityEngine.InputSystem.InputDevice device) {
			var keyboard = device as UnityEngine.InputSystem.Keyboard;
			if (keyboard == null) return;
			if (!eventPtr.IsA<UnityEngine.InputSystem.LowLevel.StateEvent>() && !eventPtr.IsA<UnityEngine.InputSystem.LowLevel.DeltaStateEvent>()) return;
			if (UnityEngine.InputSystem.InputControlExtensions.ReadValueFromEvent(keyboard.escapeKey, eventPtr, out float value) && value > 0f) _escape = true;
		}

		public override void OnUpdate() {
			if (!_escape) return;
			_escape = false;
			if (View != null) Press.Left(View.cancelButton);
		}
	}
}
