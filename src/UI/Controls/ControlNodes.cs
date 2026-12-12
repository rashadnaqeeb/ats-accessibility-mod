using System;
using System.Collections.Generic;
using ATSAccessibility.Screens;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.View;
using Eremite.View.Popups.Consumption;
using Eremite.View.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ATSAccessibility.UI.Controls {
	/// <summary>
	/// Graph nodes over the game's live controls: one factory per kind of control the game uses.
	/// Given the live control a factory produces its name, its state read at the moment of
	/// speaking, and its actions, which press or set that same control (<see cref="Press"/>,
	/// <see cref="Set"/>, <see cref="TextEntry"/>). No node keeps a copy of the control's state.
	///
	/// Every node made here:
	/// - is named by <see cref="ControlLabels.Of"/> unless the screen passes its own label;
	/// - says "disabled" while the control cannot be used, and "Unavailable" when the player
	///   presses it anyway (a ButtonAdv also plays its own failed-click sound);
	/// - reads the game's own tooltip for the control on Space (<see cref="Details.OfControl"/>).
	///   A screen that knows what the control stands for replaces it with
	///   <c>.WithDetails(model)</c>.
	///
	/// Most screens do not call these directly: the <see cref="GraphBuilderControls"/> extensions
	/// (<c>b.Button(control)</c>, <c>b.Toggle(control)</c>...) add a node in one line and skip a
	/// control the game is not showing.
	/// </summary>
	public static class ControlNodes {
		// ---- identity ----

		/// <summary>The focus identity of a node over a live control: focus follows the control
		/// object, and falls back to its instance id.</summary>
		public static ControlId Id(Component control) => ControlId.Referenced(control, "control:" + control.GetInstanceID());

		// ---- refusal ----

		private static int _refusedFrame = -1;

		/// <summary>Say that the control could not be used (see <see cref="Step"/> for Left and
		/// Right). Also keeps the node's state line quiet
		/// for this press, so the refusal is what the player hears.</summary>
		public static void Refuse() {
			_refusedFrame = Time.frameCount;
			string why = null;
			try {
				why = _reason?.Invoke();
			} catch (Exception e) {
				Main.Log?.Error("[controls] refusal reason threw: " + e.Message);
			}
			if (string.IsNullOrWhiteSpace(why)) {
				if (_stepping) return;
				// While a tutorial runs, a control with no reason of its own is one the tutorial
				// holds back: the game's words for that, "Locked for now".
				why = Loc.T(InTutorial() ? "common.press.tutorial_locked" : "common.press.unavailable");
			}
			Tts.Speak(why, interrupt: !_queued);
		}

		private static bool _queued;

		/// <summary>Run a press whose refusal must not cut off what was just said: a tab pressed as the
		/// focus lands on it says why it is locked after its name.</summary>
		public static void Queued(Action press) {
			_queued = true;
			try {
				press();
			} finally {
				_queued = false;
			}
		}

		// The game's own test for a tutorial in progress, when its services are up.
		private static bool InTutorial() {
			var meta = Eremite.Controller.MetaController.Instance;
			var tutorial = meta != null && meta.MetaServices != null ? meta.MetaServices.TutorialService : null;
			return tutorial != null && tutorial.IsActive();
		}

		/// <summary>Refuse a press that is not made on a node (a key straight from the map), giving
		/// the reason a node's <see cref="WithRefusal"/> would.</summary>
		public static void Refuse(Func<string> reason) => Reasoned(reason, Refuse);

		private static bool _stepping;

		/// <summary>Run a Left or Right on a value. One that is refused without a reason stays
		/// silent: the value is at its end, and "Unavailable" would sound like the control is.</summary>
		internal static void Step(Action adjust) {
			_stepping = true;
			try {
				adjust();
			} finally {
				_stepping = false;
			}
		}

		// The reason the node being pressed gives for a refusal (see WithRefusal), for the length of
		// that press.
		private static Func<string> _reason;

		/// <summary>When a press on this node is refused, say the game's own reason instead of
		/// "Unavailable": what the game shows the player for it (a price in red, the tooltip on the
		/// greyed button: "Not enough Amber"). <paramref name="reason"/> is asked at the moment of
		/// the refusal; when it has nothing to say the node says "Unavailable" as everywhere, or
		/// "Locked for now" while a tutorial runs. Put it last in the line: it covers the node's Enter, Backspace and Left and
		/// Right as they are at that point.</summary>
		public static NodeVtable WithRefusal(this NodeVtable node, Func<string> reason) {
			var activate = node.OnActivate;
			var secondary = node.OnSecondary;
			var adjust = node.OnAdjust;
			if (activate != null) node.OnActivate = () => Reasoned(reason, activate);
			if (secondary != null) node.OnSecondary = () => Reasoned(reason, secondary);
			if (adjust != null) node.OnAdjust = (sign, large) => Reasoned(reason, () => adjust(sign, large));
			return node;
		}

		private static void Reasoned(Func<string> reason, Action press) {
			var outer = _reason;
			_reason = reason;
			try {
				press();
			} finally {
				_reason = outer;
			}
		}

		private static bool Refused => _refusedFrame == Time.frameCount;

		// Read a text before a press, contained: a throw here must not stop the click being sent.
		private static string Safely(Func<string> text) {
			if (text == null) return null;
			try {
				return text();
			} catch (Exception e) {
				Main.Log?.Error("[controls] text read before a press threw: " + e.Message);
				return null;
			}
		}

		/// <summary>A state line that stays silent on the frame of a refusal (the refusal is what the
		/// player hears).</summary>
		public static Func<string> Unrefused(Func<string> state) => () => Refused ? null : state();

		/// <summary>A left click on a game control, with <see cref="Refuse"/> when the control
		/// cannot be used. This is what a node's Enter does; a screen that presses a control from
		/// a handler of its own calls it too, so the refusal is never forgotten.</summary>
		public static void Click(Component control) {
			if (!Press.Left(control)) Refuse();
		}

		/// <summary>The same for a right click.</summary>
		public static void RightClick(Component control) {
			if (!Press.Right(control)) Refuse();
		}

		/// <summary>A click the game may take and answer only with its failed sound.
		/// <paramref name="dead"/> is what the caller found before the press: this click will do
		/// nothing. It is then refused with <paramref name="why"/> (null: the usual words).</summary>
		public static void Click(Component control, bool dead, Func<string> why) {
			if (!Press.Left(control)) Refuse();
			else if (dead) Refuse(why);
		}

		/// <summary>The same for a right click.</summary>
		public static void RightClick(Component control, bool dead, Func<string> why) {
			if (!Press.Right(control)) Refuse();
			else if (dead) Refuse(why);
		}

		/// <summary>For a node whose press the game may take and answer only with its failed
		/// sound. <paramref name="why"/> is asked before the press (a taken click can change the
		/// answer, or close the list); when it gives a reason, that is spoken as the refusal
		/// after the press, and the node's own answer stays quiet.</summary>
		public static NodeVtable WithDeadClick(this NodeVtable node, Func<string> why) {
			var press = node.OnActivate;
			if (press == null) return node;
			node.OnActivate = () => {
				string reason = Safely(why);
				press();
				if (!string.IsNullOrEmpty(reason) && !Refused) Refuse(() => reason);
			};
			return node;
		}

		/// <summary>A button while the game lets it be pressed, else a plain line with the same
		/// words. The game switches such a slot's button on and off; under one id the node keeps
		/// its place either way.</summary>
		public static NodeVtable ButtonOrLine(Component button, bool pressable, Func<string> label)
			=> pressable ? Button(button, label) : GraphNodes.Text(label);

		/// <summary>An effect slot in a building's panel: the effect in a few words as everywhere
		/// in the mod ("6 Tools", "Reinforced Axes: +35%"), its page on Space. Where the game
		/// gives the slot its preview button (an effect that can be looked at on the map or in
		/// the encyclopedia), Enter presses it. <paramref name="phrase"/> puts the effect's words into
		/// a longer line; <paramref name="value"/> is said after it.</summary>
		public static NodeVtable Effect(Eremite.View.HUD.EffectSlot slot, Func<string, string> phrase = null, Func<string> value = null, bool live = true) {
			Func<string> name = () => Spoken.Effect(slot.model);
			Func<string> text = phrase != null ? () => phrase(name()) : name;
			var node = ButtonOrLine(slot.interactionButton, GraphBuilderControls.Shown(slot.interactionButton), text);
			node.SearchText = name;
			if (value != null) node.WithValue(value, live);
			return node.WithThing(() => slot.model);
		}

		/// <summary>Say more in answer to a press or a step: <paramref name="answer"/> is given the
		/// node's own answer (its new state) and returns the whole line. When the node has nothing
		/// to say, as after a refusal, nothing is said.</summary>
		public static NodeVtable WithAnswer(this NodeVtable node, Func<string, string> answer) {
			var state = node.StateText;
			if (state == null) return node;
			node.StateText = () => {
				string said = state();
				return string.IsNullOrEmpty(said) ? null : answer(said);
			};
			return node;
		}

		// The enabled state a node says: the control can be used, or it is not shown at all. A
		// control the game has just hidden is going away with the next render; until then it must
		// not be read as "disabled". (A press on it is still refused, by Press.)
		private static Func<bool> Usable(Component control) => () => Press.Usable(control);

		private static Func<string> NameOf(Component control, Func<string> label) => label ?? (() => ControlLabels.Of(control));

		private static NodeVtable Finish(NodeVtable node, Component control) => node.WithControlDetails(control);

		// ---- buttons ----

		/// <summary>Anything the player clicks: Unity's Button, the game's ButtonAdv and
		/// MultiButton, an AmountButton, or any other object with a click handler. Enter is the left
		/// click. Backspace is the right click when the control is a MultiButton that has one.</summary>
		public static NodeVtable Button(Component button, Func<string> label = null) {
			var node = GraphNodes.Button(NameOf(button, label), null, Usable(button));
			node.OnActivate = () => Click(button);
			if (HasRightClick(button)) node.OnSecondary = () => RightClick(button);
			return Finish(node, button);
		}

		/// <summary>Whether a control answers a right click: a MultiButton with a right listener of
		/// the game's own (its sound component adds one of its own to every MultiButton).</summary>
		public static bool HasRightClick(Component control) {
			var multi = control as MultiButton ?? (control != null ? control.GetComponent<MultiButton>() : null);
			if (multi == null) return false;
			int sounds = multi.GetComponent<MultiButtonSound>() != null ? 1 : 0;
			return multi.RightClickCallbacks > sounds;
		}

		/// <summary>A button the game makes the player hold down before it acts (a ChargedButton:
		/// cancelling a glade event, declining a save fix). Enter must be held too, about a second;
		/// letting go early cancels, as it does for the mouse. The game plays its own charging and
		/// done sounds.</summary>
		public static NodeVtable HoldButton(ChargedButton button, Func<string> label = null) {
			var node = GraphNodes.Button(NameOf(button, label), null, Usable(button));
			node.OnActivate = () => {
				if (!Press.Hold(button)) Refuse();
				else Tts.Speak(Loc.T("common.press.hold"), interrupt: true);
			};
			return Finish(node, button);
		}

		// ---- toggles ----

		private static string OnOff(bool on) => Loc.T(on ? "common.value.on" : "common.value.off");

		private static NodeVtable ToggleNode(Component owner, Component clicked, Func<string> label, Func<string> state) {
			var node = new NodeVtable {
				ControlType = ControlTypes.Toggle,
				Announcements = new List<NodeAnnouncement> {
					GraphNodes.LabelPart(NameOf(owner, label)),
					GraphNodes.ValuePart(state),
					GraphNodes.DisabledPart(Usable(clicked)),
				},
				SearchText = NameOf(owner, label),
				StateText = Unrefused(state),
				OnActivate = () => Click(clicked),
			};
			return Finish(node, owner);
		}

		/// <summary>A tracking switch (an order, a deed, a good) says "Tracked" or "Not tracked" when
		/// pressed, not on or off.</summary>
		public static NodeVtable SaysTracked(this NodeVtable node, Func<bool> tracked) {
			node.StateText = Unrefused(() => Loc.T(tracked() ? "common.state.tracked" : "common.state.untracked"));
			return node;
		}

		/// <summary>A Unity Toggle (the options popup's checkboxes, the order and deed trackers).
		/// Enter clicks it.</summary>
		public static NodeVtable Toggle(Toggle toggle, Func<string> label = null)
			=> ToggleNode(toggle, toggle, label, () => OnOff(toggle.isOn));

		/// <summary>The game's ToggleButton (a checkmark or icon over a plain Button). It has no
		/// label of its own, so the row's text names it unless the screen passes one.</summary>
		public static NodeVtable Toggle(ToggleButton toggle, Func<string> label = null)
			=> ToggleNode(toggle, toggle.button, label, () => OnOff(toggle.IsOn()));

		/// <summary>The game's ToggleMultiButton (the storage panel's good checkboxes).</summary>
		public static NodeVtable Toggle(ToggleMultiButton toggle, Func<string> label = null)
			=> ToggleNode(toggle, toggle.button, label, () => OnOff(toggle.IsOn()));

		/// <summary>The consumption popup's three-state master toggle: on, off or mixed.</summary>
		public static NodeVtable Toggle(MasterToggle toggle, Func<string> label = null)
			=> ToggleNode(toggle, toggle.button, label, () => toggle.state == MasterToggleState.Mixed
				? Loc.T("common.value.mixed")
				: OnOff(toggle.state == MasterToggleState.All));

		/// <summary>Any button the game treats as a two-state switch, with the state read from the
		/// view (a lock button, a mode switch).</summary>
		public static NodeVtable Toggle(Component button, Func<bool> isOn, Func<string> label = null)
			=> ToggleNode(button, button, label, () => OnOff(isOn()));

		// ---- sliders and steppers ----

		/// <summary>A Unity Slider the player can move. Left and Right step it; with Shift a large
		/// step. The value is spoken as the game shows it when
		/// <paramref name="value"/> gives the game's own text for it, else as a whole number or a
		/// percentage of the range.</summary>
		public static NodeVtable Slider(Slider slider, Func<string> label = null, Func<string> value = null) {
			Func<string> shown = value ?? (() => SliderValue(slider));
			var node = GraphNodes.Slider(NameOf(slider, label), shown, null, Usable(slider));
			node.StateText = Unrefused(shown);
			node.OnAdjust = (sign, large) => {
				if (!Set.SliderStep(slider, sign, large)) Refuse();
			};
			return Finish(node, slider);
		}

		/// <summary>A slider's value for speech: the number itself on a whole-number slider, else
		/// its place in the range as a percentage.</summary>
		public static string SliderValue(Slider slider) {
			if (slider.wholeNumbers) return Mathf.RoundToInt(slider.value).ToString();
			float range = slider.maxValue - slider.minValue;
			int percent = range <= 0f ? 0 : Mathf.RoundToInt((slider.value - slider.minValue) / range * 100f);
			return Loc.T("common.value.percent", new { value = percent });
		}

		/// <summary>A number with a minus and a plus button beside it (priorities, recipe limits,
		/// trade offer amounts). Left and Right click the game's buttons. A large step (Shift) is
		/// the game's own Shift and click (<see cref="ClickModifier.More"/>), so it does whatever
		/// that does in the panel: ten at a time on a recipe limit, "everywhere" on a priority.
		/// Where the panel gives Shift no meaning it is a plain click. Ctrl and Left or Right is a
		/// plain click with Ctrl really held, which the game reads itself (five at a time on a
		/// recipe limit).</summary>
		public static NodeVtable Stepper(Func<string> label, Func<string> value, Component minus, Component plus) {
			var node = GraphNodes.Slider(label, value, null, () => Usable(minus)() || Usable(plus)());
			node.StateText = Unrefused(value);
			node.OnAdjust = (sign, large) => {
				if (!Press.Left(sign > 0 ? plus : minus, large ? ClickModifier.More : ClickModifier.None)) Refuse();
			};
			return node;
		}

		/// <summary>A stepper whose number can also be typed: Enter types into the game's own
		/// field. The value is read on arrival and after each step, not watched: typing into the
		/// field already speaks every change and the result.</summary>
		public static NodeVtable TypedStepper(Func<string> label, Func<string> value, Component minus, Component plus, TMP_InputField input) {
			var node = Stepper(label, value, minus, plus);
			node.Announcements = new List<NodeAnnouncement> {
				GraphNodes.LabelPart(label),
				GraphNodes.ValuePart(value, live: false),
				GraphNodes.DisabledPart(() => Press.Usable(minus) || Press.Usable(plus)),
			};
			var stepped = node.StateText;
			node.StateText = () => _typingFrame == Time.frameCount ? null : stepped();
			node.OnActivate = () => {
				_typingFrame = Time.frameCount;
				if (!TextEntry.Begin(input, label)) Refuse();
			};
			return node;
		}

		// The frame Enter started typing into a stepper's field: the edit speaks for itself on that frame.
		private static int _typingFrame = -1;

		// ---- dropdowns ----

		/// <summary>A dropdown. Enter opens its options as a list, starting on the current one;
		/// Enter there picks, Escape leaves it unchanged. <paramref name="look"/>: the thing F2
		/// describes for an option, when the options are things. <paramref name="about"/> and
		/// <paramref name="details"/>: an option's description and its Space.</summary>
		public static NodeVtable Dropdown(TMP_Dropdown dropdown, Func<string> label = null, Func<int, object> look = null,
			Func<int, string> about = null, Action<int> details = null) {
			Func<string> name = NameOf(dropdown, label);
			var node = GraphNodes.Dropdown(name, () => DropdownValue(dropdown), null, Usable(dropdown));
			node.OnActivate = () => {
				if (!Press.CanPress(dropdown)) { Refuse(); return; }
				var options = new List<string>();
				foreach (var option in dropdown.options) options.Add(option.text);
				ChoiceSubmenuScreen.Open(name(), options, dropdown.value, index => {
					if (!Set.Dropdown(dropdown, index)) Refuse();
				}, details, look, about);
			};
			if (look != null) node.Look = () => look(dropdown.value);
			return Finish(node, dropdown);
		}

		/// <summary>The text of a dropdown's current option.</summary>
		public static string DropdownValue(TMP_Dropdown dropdown) {
			int index = dropdown.value;
			return index >= 0 && index < dropdown.options.Count ? dropdown.options[index].text : null;
		}

		// ---- text ----

		/// <summary>One of the game's text fields. Enter starts typing in it
		/// (<see cref="TextEntry"/>); the field's text is its value.</summary>
		public static NodeVtable TextField(TMP_InputField field, Func<string> label = null) {
			Func<string> name = NameOf(field, label);
			var node = new NodeVtable {
				ControlType = ControlTypes.TextField,
				Announcements = new List<NodeAnnouncement> {
					GraphNodes.LabelPart(name),
					// Not live: the edit speaks its own result when it ends.
					GraphNodes.ValuePart(() => string.IsNullOrEmpty(field.text) ? Loc.T("common.value.blank") : field.text, live: false),
					GraphNodes.DisabledPart(Usable(field)),
				},
				SearchText = name,
				OnActivate = () => {
					if (!TextEntry.Begin(field, name)) Refuse();
				},
			};
			return Finish(node, field);
		}

		/// <summary>A line of the game's own text, read live.</summary>
		public static NodeVtable Text(TMP_Text text) => GraphNodes.Text(() => text.text);

		// ---- tabs ----

		/// <summary>A tab: any button the game uses to switch pages, with the picked state read
		/// from the view. Enter clicks it.</summary>
		public static NodeVtable Tab(Component button, Func<bool> selected, Func<string> label = null) {
			var node = GraphNodes.Tab(NameOf(button, label), selected, () => Click(button));
			var parts = new List<NodeAnnouncement>(node.Announcements) { GraphNodes.DisabledPart(Usable(button)) };
			node.Announcements = parts;
			node.StateText = Unrefused(node.StateText);
			return Finish(node, button);
		}

		/// <summary>One of several exclusive buttons (a camp's cutting modes, a ring's choices): a
		/// button of the game's with the picked state read from the view. It says "selected" while
		/// picked; Enter clicks it.</summary>
		public static NodeVtable Choice(Component button, Func<bool> selected, Func<string> label = null) {
			var node = Tab(button, selected, label);
			node.ControlType = ControlTypes.RadioButton;
			node.PressOnFocus = null; // a choice is made with Enter
			return node;
		}

		/// <summary>A tab of the game's TabsPanel (options, profiles): picked while its page is shown.</summary>
		public static NodeVtable Tab(TabsButton tab, Func<string> label = null)
			=> Tab(tab.button, () => tab.content != null && tab.content.activeSelf, label ?? (() => ControlLabels.Of(tab)));

		/// <summary>A tab of a building panel's AnimatedTabsPanel.</summary>
		public static NodeVtable Tab(AnimatedTab tab, AnimatedTabsPanel panel, Func<string> label = null)
			=> Tab(tab.button, () => panel.current == tab, label ?? (() => ControlLabels.Of(tab)));

		// ---- fluent adjustments ----

		/// <summary>Add a live value after the label ("Change profile, Default").</summary>
		public static NodeVtable WithValue(this NodeVtable node, Func<string> value, bool live = true) {
			node.Announcements = new List<NodeAnnouncement>(node.Announcements) { GraphNodes.ValuePart(value, live) };
			return node;
		}

		/// <summary>Add any other announcement part. A description takes the place of the one the game's
		/// tooltip gave the node.</summary>
		public static NodeVtable With(this NodeVtable node, NodeAnnouncement part) {
			if (part.Kind == AnnouncementKinds.Tooltip) node.NoDescription();
			node.Announcements = new List<NodeAnnouncement>(node.Announcements) { part };
			return node;
		}

		/// <summary>A control that is two at once, such as a switch whose Left and Right also step
		/// a priority: its role says both ("toggle, slider"). The node's own type stays the
		/// first, and its role setting covers both words.</summary>
		public static NodeVtable AlsoRole(this NodeVtable node, ControlType other) {
			string first = node.ControlType?.Key;
			return node.With(new NodeAnnouncement(() => Spoken.Join(
				first != null ? Loc.T("common.role." + first) : null, Loc.T("common.role." + other.Key)), kind: AnnouncementKinds.Role));
		}

		/// <summary>Set what Space reads: <c>Details.OfText(...)</c> and the like. For a thing of the
		/// game's use <see cref="WithThing{T}"/>, which also says what it does.</summary>
		public static NodeVtable WithDetails(this NodeVtable node, Action details) {
			node.OnDetails = details;
			return node;
		}

		/// <summary>Details that are a plain text with a header. One paragraph is the node's
		/// description as well: spoken with it, under the player's Description setting.</summary>
		public static NodeVtable WithText(this NodeVtable node, Func<string> header, Func<string> body) {
			node.OnDetails = Details.OfText(header, body);
			return node.With(GraphNodes.TooltipPart(() => TooltipReader.OneParagraph(body())));
		}

		/// <summary>The same for a control the game may replace under the node.</summary>
		public static NodeVtable WithControlDetails(this NodeVtable node, Func<Component> source) {
			node.OnDetails = () => Details.OpenControl(source());
			var name = node.SearchText;
			return node.With(GraphNodes.TooltipPart(() => TooltipReader.DescriptionOf(source(), name?.Invoke())));
		}

		/// <summary>What the look key (F2) describes on a node whose details are not about a thing.</summary>
		/// <summary>The game object the focus shows on while this line has it (<see cref="NodeVtable.Shows"/>).</summary>
		public static NodeVtable WithShows(this NodeVtable node, Func<Component> shows) {
			node.Shows = shows;
			return node;
		}

		public static NodeVtable WithLook(this NodeVtable node, Func<object> thing) {
			node.Look = thing;
			return node;
		}

		/// <summary>What the game's tooltip on an object says about a node. One paragraph, such as what a
		/// button does, is the node's description: spoken with it, under the player's Description
		/// setting. Space opens the whole tooltip, which is where a longer one is read.</summary>
		public static NodeVtable WithControlDetails(this NodeVtable node, Component source) {
			node.OnDetails = Details.OfControl(source);
			var name = node.SearchText;
			return node.With(GraphNodes.TooltipPart(() => TooltipReader.DescriptionOf(source, name?.Invoke())));
		}

		/// <summary>The node stands for a thing of the game's, looked up live: Space opens the thing's
		/// page. Where its name alone does not say what it does (a perk, a mystery), that is the
		/// node's description, unless it has one.</summary>
		public static NodeVtable WithThing<T>(this NodeVtable node, Func<T> thing) {
			node.OnDetails = Details.Of(thing);
			Func<string> own = null;
			foreach (var part in node.Announcements)
				if (part.Kind == AnnouncementKinds.Tooltip) own = part.Text;
			return node.With(GraphNodes.TooltipPart(() => {
				string said = own?.Invoke();
				return string.IsNullOrEmpty(said) ? Details.DoesOf(thing()) : said;
			}));
		}

		/// <summary>Leave out the description the game's tooltip gave the node: its line says the same in
		/// the mod's words.</summary>
		public static NodeVtable NoDescription(this NodeVtable node) {
			var parts = new List<NodeAnnouncement>();
			foreach (var part in node.Announcements)
				if (part.Kind != AnnouncementKinds.Tooltip) parts.Add(part);
			node.Announcements = parts;
			return node;
		}

		/// <summary>Add the price a good slot shows after the name: "Reroll, 10 Amber".</summary>
		public static NodeVtable WithPrice(this NodeVtable node, Eremite.View.HUD.GoodSlot price)
			=> node.WithValue(() => GraphBuilderControls.Shown(price) ? Spoken.Good(price) : null);

		/// <summary>Say what came of pressing the node: <paramref name="result"/> is asked right
		/// after an Enter the control took, and spoken (it answers the key, so it interrupts). A
		/// refused press says "Unavailable" as everywhere and no result. Use it wherever a press
		/// changes something the player would otherwise have to go and look for: a reroll's new
		/// offer, a delivered order, a mark set. Null or empty = nothing to say this time.</summary>
		public static NodeVtable WithResult(this NodeVtable node, Func<string> result)
			=> node.WithResult(() => null, _ => result());

		/// <summary>The same on a node that is not itself over the control to press (a line that
		/// stands for a whole slot): Enter clicks <paramref name="control"/>, then says the result.</summary>
		public static NodeVtable WithResult(this NodeVtable node, Component control, Func<string> result)
			=> node.Pressing(control).WithResult(result);

		/// <summary>The same, with the text read before the press.</summary>
		public static NodeVtable WithResult(this NodeVtable node, Component control, Func<string> before, Func<string, string> result)
			=> node.Pressing(control).WithResult(before, result);

		/// <summary>Make Enter on a node click this control (with the refusal spoken), with one of
		/// the game's click modifiers held when given.</summary>
		public static NodeVtable Pressing(this NodeVtable node, Component control, ClickModifier modifier = ClickModifier.None) {
			node.OnActivate = () => {
				if (!Press.Left(control, modifier)) Refuse();
			};
			return node;
		}

		/// <summary>The same for a result that names something the press does away with:
		/// <paramref name="before"/> is read just before the press and handed to
		/// <paramref name="result"/>.</summary>
		public static NodeVtable WithResult(this NodeVtable node, Func<string> before, Func<string, string> result) {
			var press = node.OnActivate;
			bool pressed = false;
			string was = null;
			node.OnActivate = () => {
				was = Safely(before);
				_refusedFrame = -1;
				press?.Invoke();
				pressed = press != null && !Refused;
			};
			node.StateText = () => pressed ? result(was) : null;
			return node;
		}

		/// <summary>
		/// For an option of a pick popup: say what was picked. After the pick the game either
		/// closes the popup or fills the same slots with the next pick. Then focus goes to the first
		/// option, which is read after the result. Nothing is said when the press changed nothing.
		/// </summary>
		/// <param name="button">The option's pick button, which Enter clicks.</param>
		/// <param name="slot">The option's slot, which the game hides when it is not used.</param>
		/// <param name="shown">Whether the popup is still up.</param>
		/// <param name="offer">Everything on offer, as text, to tell that the game moved on to
		/// another pick. (This slot alone will not do: the next pick may put the same option in
		/// it.) Null for a popup that always closes on a pick.</param>
		/// <param name="name">The option's name.</param>
		/// <param name="line">The option as it is read on arrival.</param>
		/// <param name="first">The control of the first option now shown, for a popup that can bring
		/// another pick.</param>
		public static NodeVtable WithPick(this NodeVtable node, Component button, Component slot, Func<bool> shown, Func<string> offer,
			Func<string> name, Func<string> line, Func<Component> first = null)
			=> node.Pressing(button).WithPick(slot, shown, offer, name, line, first);

		/// <summary>The same on a node whose Enter already presses the option's button.</summary>
		public static NodeVtable WithPick(this NodeVtable node, Component slot, Func<bool> shown, Func<string> offer,
			Func<string> name, Func<string> line, Func<Component> first = null) {
			var press = node.OnActivate;
			bool pressed = false;
			string was = null;
			string picked = null;
			bool stays = true; // focus is on the first option already, so nothing reads it by itself
			node.OnActivate = () => {
				was = Safely(offer);
				picked = Safely(name);
				_refusedFrame = -1;
				press?.Invoke();
				pressed = press != null && !Refused;
				stays = true;
				if (pressed && first != null && shown() && (!GraphBuilderControls.Shown(slot) || offer != null && offer() != was)) {
					var next = first();
					stays = next == null || next.transform.IsChildOf(slot.transform);
					if (!stays) Navigation.FocusNode(Id(next));
				}
			};
			node.StateText = () => {
				if (!pressed) return null;
				if (!shown() || !stays || !GraphBuilderControls.Shown(slot)) return Loc.T("common.pick.picked", new { name = picked });
				if (offer == null || offer() == was) return null;
				return Loc.T("common.pick.picked_next", new { name = picked, next = line() });
			};
			return node;
		}

		/// <summary>For a button that fills the screen with something else (a reroll, the next page):
		/// after a press the control took, focus goes to <paramref name="target"/>, the top of what is
		/// new, and reads it. Put it after <see cref="WithResult(NodeVtable, Func{string})"/>.</summary>
		public static NodeVtable ThenFocus(this NodeVtable node, Func<Component> target) => node.ThenFocusId(() => {
			var control = target();
			return control != null ? Id(control) : null;
		});

		public static NodeVtable ThenFocusId(this NodeVtable node, Func<ControlId> target) {
			var press = node.OnActivate;
			node.OnActivate = () => {
				_refusedFrame = -1;
				press?.Invoke();
				if (press == null || Refused) return;
				var id = target();
				if (id == null) return;
				Tts.Stop(); // what focus lands on answers the key
				Navigation.FocusNode(id);
			};
			return node;
		}

		/// <summary>Make Backspace right-click a control (for a right click the factory cannot see:
		/// a second control that stands for it, or a handler outside MultiButton). After the click
		/// the node says <paramref name="result"/> when given, else its state line.</summary>
		public static NodeVtable WithRightClick(this NodeVtable node, Component control, Func<string> result = null)
			=> node.WithSecondaryPress(() => Press.Right(control), result);

		private static NodeVtable WithSecondaryPress(this NodeVtable node, Func<bool> press, Func<string> result) {
			bool pressed = false;
			node.OnSecondary = () => {
				pressed = press();
				if (!pressed) Refuse();
			};
			if (result != null) node.SecondaryText = () => pressed ? result() : null;
			return node;
		}

		/// <summary>Make the node's name a live part: spoken again when it changes while focused.
		/// For a node whose name is the state the player watches (a slot that fills, a line that
		/// counts). Not for anything that changes by itself all the time.</summary>
		public static NodeVtable WithLiveName(this NodeVtable node) {
			var parts = new List<NodeAnnouncement>(node.Announcements);
			for (int i = 0; i < parts.Count; i++)
				if (parts[i].Kind == AnnouncementKinds.Label) parts[i] = new NodeAnnouncement(parts[i].Text, live: true, kind: AnnouncementKinds.Label);
			node.Announcements = parts;
			return node;
		}

		/// <summary>Make Backspace click a control with one of the game's click modifiers held
		/// (what Shift and click, or Ctrl and click, does on it). After the click the node says
		/// <paramref name="result"/> when given, else its state line.</summary>
		public static NodeVtable WithModifiedClick(this NodeVtable node, Component control, ClickModifier modifier, Func<string> result = null)
			=> node.WithSecondaryPress(() => Press.Left(control, modifier), result);

		/// <summary>Make Backspace do something else the game offers on this control.</summary>
		public static NodeVtable WithSecondary(this NodeVtable node, Action secondary) {
			node.OnSecondary = secondary;
			return node;
		}
	}
}
