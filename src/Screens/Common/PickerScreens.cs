using System.Collections.Generic;
using ATSAccessibility.Map.Tools;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings.UI;
using Eremite.Buildings.UI.Ports;
using Eremite.Controller;
using Eremite.Services;
using Eremite.View.HUD;
using Eremite.View.HUD.Construction;
using Eremite.View.UI;
using UnityEngine;

namespace ATSAccessibility.Screens.Common {
	/// <summary>
	/// The ring of goods the game shows when a requirement can be paid with one of several goods
	/// (a glade event, the poro). The game has no control to click here: it marks the good the
	/// mouse is over, and its own update loop watches the raw mouse button to take the marked one.
	/// So Enter on a good does the two things the mouse does, through the game's own code: it
	/// sends the slot the pointer (and takes it away from the others), which marks it, and then
	/// runs the ring's own click handler, which takes the marked good and closes the ring, or
	/// refuses the locked one (the good already chosen, read as "selected") with the game's
	/// failed sound. Escape is the ring's own back handler.
	/// </summary>
	public sealed class GoodsMenuScreen: TooltipScreen<GoodsMenu> {
		protected override void Build(GraphBuilder b, GoodsMenu menu) {
			foreach (var slot in menu.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				// The ring locks the goods that are already chosen: this slot's own, which reads as
				// selected, and any chosen in another slot of the same side, which reads as
				// disabled. The game refuses a pick of either.
				var node = GraphNodes.ChoiceOption(
					() => Loc.T("common.pick.good", new { name = slot.Good.DisplayName, need = slot.Good.amount, have = slot.GetAmount() }),
					() => IsCurrent(menu, slot), () => Pick(menu, slot));
				node.Announcements = new List<NodeAnnouncement>(node.Announcements) {
					GraphNodes.DisabledPart(() => slot.isAllowed || IsCurrent(menu, slot)),
				};
				node.OnDetails = Details.Of(() => slot.Good);
				b.AddItem(ControlNodes.Id(slot), node);
			}
		}

		// The ring is shown at the goods slot that opened it, and that slot knows its current good.
		private static bool IsCurrent(GoodsMenu menu, GoodsMenuSlot slot) {
			var opener = menu.target != null ? menu.target.GetComponent<GoodsSetSlot>() : null;
			return opener != null && slot.Good != null && opener.current.name == slot.Good.Name;
		}

		private static void Pick(GoodsMenu menu, GoodsMenuSlot pick) {
			foreach (var slot in menu.slots)
				if (slot != pick && slot.ActiveInHierarchy) Press.PointerExit(slot);
			Press.PointerEnter(pick);
			bool allowed = pick.isAllowed;
			bool current = IsCurrent(menu, pick);
			menu.OnClicked();
			if (!allowed) ControlNodes.Refuse(() => Loc.T(current ? "common.state.selected" : "common.pick.other_slot"));
		}
	}

	/// <summary>
	/// The ring of alternative ingredients of a recipe. Each is a switch: Enter clicks its button,
	/// which allows or forbids the ingredient. The game cycles an ingredient's priority (0 to 3) on
	/// Shift and click; here that is Right (Left goes the other way round the cycle, by three such
	/// clicks) or Backspace. Escape is the ring's own back handler.
	/// </summary>
	public sealed class IngredientsMenuScreen: TooltipScreen<IngredientsMenu> {
		protected override void Build(GraphBuilder b, IngredientsMenu menu) {
			foreach (var slot in menu.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var node = b.Toggle(slot.button, () => slot.state.allowed,
					() => Loc.T("common.pick.good", new { name = MB.Settings.GetGood(slot.state.good).displayName.Text, need = slot.state.good.amount, have = slot.GetAmount() }));
				node.With(new NodeAnnouncement(() => slot.state.priority > 0 ? Priority(slot) : null, kind: AnnouncementKinds.Value));
				var allowed = node.StateText;
				// Whether the key that ran changed the priority. Every key acts on a freshly declared
				// node, so this starts false each time.
				bool changed = false;
				node.StateText = () => changed ? PriorityChanged(slot) : allowed?.Invoke();
				node.OnAdjust = (sign, large) => changed = NextPriority(slot, sign > 0 ? 1 : 3);
				node.OnSecondary = () => changed = NextPriority(slot, 1); // the state line says the new priority
				node.OnDetails = Details.Of(() => slot.state.good);
			}
		}

		private static string Priority(IngredientsMenuSlot slot) => Loc.T("common.pick.priority", new { number = slot.state.priority });

		// After a change of priority: the game also switches an ingredient on when its priority is
		// raised, so the line says both.
		private static string PriorityChanged(IngredientsMenuSlot slot) => Loc.T("common.pick.priority_state",
			new { number = slot.state.priority, state = Loc.T(slot.state.allowed ? "common.value.on" : "common.value.off") });

		private static bool NextPriority(IngredientsMenuSlot slot, int clicks) {
			for (int i = 0; i < clicks; i++)
				if (!Press.Left(slot.button, ClickModifier.More)) { ControlNodes.Refuse(); return false; }
			return true;
		}
	}

	/// <summary>
	/// Every ring menu built on the game's RadialMenu: the worker's species (RacesMenu), a
	/// cornerstone forge's hooks, effects and picture, a port's building category. One screen
	/// serves them all, over whichever is showing. Each choice is the slot's own button; the
	/// picked one says "selected". A species reads its name and how many of it are free. Escape
	/// is the ring's own back handler.
	/// </summary>
	public sealed class RadialMenuScreen: ViewScreen<RadialMenu> {
		public override string Key => "overlay.radialmenu";
		public override int Layer => Layers.Overlay;

		// Several ring classes, one showing at a time: looked up afresh while none is found shown.
		protected override RadialMenu Resolve() {
			var current = base.Resolve();
			return current != null && current.gameObject.activeInHierarchy ? current : Locate();
		}

		protected override RadialMenu Locate() {
			var controller = MainController.Instance;
			var service = controller != null && controller.AppServices != null ? controller.AppServices.TooltipsService as TooltipsService : null;
			if (service == null) return null;
			foreach (var tooltip in service.tooltips.Values)
				if (tooltip is RadialMenu menu && menu != null && menu.gameObject.activeInHierarchy) return menu;
			return null;
		}

		protected override bool IsShown(RadialMenu menu) => menu.gameObject.activeInHierarchy;

		protected override void Build(GraphBuilder b, RadialMenu menu) {
			int number = 0;
			var reader = new ViewReader(b)
				.Skip(menu.backgroundButton)
				.On<RadialMenuSlot>(slot => {
					int option = ++number;
					b.Choice(slot.button, () => slot.highlight.activeSelf, () => NameOf(slot, option))
						.WithValue(() => Rating(slot), live: false)
						.WithRefusal(() => Refusal(slot));
				})
				.On<RacesMenuSlot>(slot => {
					if (slot.IsHidden()) return;
					// The slot writes its counter and greys its button in its own update, a frame or
					// two after the ring opens; until then both hold what the prefab had. So the
					// count is asked of the same service the slot asks.
					var node = GraphNodes.Button(
						() => Loc.T("common.pick.counted", new { name = slot.race.displayName.Text, count = Free(slot) }),
						() => { if (!Press.Left(slot.button)) ControlNodes.Refuse(); },
						() => Free(slot) > 0 && Press.CanReceive(slot.button), pressWhenDisabled: true);
					node.OnDetails = Details.Of(() => slot.race);
					b.AddItem(ControlNodes.Id(slot.button),
						node.WithValue(() => WorkerKeys.SpecialtyOf(slot.race, slot.building), live: false)
							.WithRefusal(() => Free(slot) > 0 ? null : Loc.T("maptools.workers.no_free")));
				});
			// The rings' extra buttons are pictures.
			if (menu is RacesMenu races) reader.Use(races.removalButton, ControlNodes.Button(races.removalButton, () => Loc.T("common.pick.remove")));
			if (menu is EffectsRadialMenu effects) {
				// "None" is the current choice while no effect is picked.
				reader.Use(effects.noneButton, ControlNodes.Choice(effects.noneButton, () => effects.current == null,
					() => ControlLabels.Of(effects.noneButton) ?? Loc.T("common.pick.none")));
			}
			reader.Read(menu.transform);
		}

		// A choice is a picture: its name is what its tooltip says, and a bare picture (the forge's
		// cornerstone pictures) is told apart by its number.
		private static string NameOf(RadialMenuSlot slot, int option) {
			string name = Details.NameOfControl(slot.button);
			if (string.IsNullOrWhiteSpace(name) && slot.HasTooltip) name = slot.GetTooltipDesc();
			if (string.IsNullOrWhiteSpace(name)) return Loc.T("common.pick.option", new { number = option });
			return name.Trim().TrimEnd('.'); // a description used as a name: no full stop before what follows
		}

		// Why the game greys a choice of the ring: a port's category of which every blueprint is
		// owned already. Null for any other.
		private static string Refusal(RadialMenuSlot slot)
			=> slot is BuildingCategoryRadialSlot category && !category.IsInteractable() ? Loc.T("common.pick.all_owned") : null;

		// The stars on a forge choice (its tier): two choices can share their text and differ only
		// by these. The game hides them where they do not apply (the penalty).
		private static string Rating(RadialMenuSlot slot) {
			UnityEngine.UI.Image stars;
			Eremite.Model.Effects.TierState tier;
			Eremite.Buildings.PerkCrafter forge;
			if (slot is HookRadialSlot hook) { stars = hook.tierIcon; tier = hook.option; forge = hook.perkCrafter; }
			else if (slot is EffectRadialSlot effect) { stars = effect.tierIcon; tier = effect.option; forge = effect.perkCrafter; }
			else return null;
			if (stars == null || !stars.enabled || tier == null || forge == null) return null;
			return Loc.T("common.pick.rating", new { rating = tier.tierIndex + 1, max = forge.model.effectsElements.gradeIcons.Length });
		}

		private static int Free(RacesMenuSlot slot) => GameMB.VillagersService.GetDefaultProfessionAmount(slot.race.Name);
	}

	/// <summary>
	/// The small editor a good in the main storage's grid view opens on a right click: the amount
	/// to keep back (a switch and a number), and whether the good is tracked on the HUD. Its title
	/// is the good's name; the controls carry the game's own labels.
	/// </summary>
	public sealed class StorageGoodScreen: TooltipScreen<SimpleStorageGoodSlotTooltip> {
		protected override string Title(SimpleStorageGoodSlotTooltip view) => view.nameText.text;
		protected override Component CloseControl(SimpleStorageGoodSlotTooltip view) => view.cancelButton;

		protected override void Build(GraphBuilder b, SimpleStorageGoodSlotTooltip view) {
			b.Text(view.descText);
			b.Text(view.labelText);
			// The limit row is a switch and an amount under one label of the game's ("Min.").
			// The switch's own picture goes stale when typing an amount switches the limit on, so
			// its state is asked of the service the switch writes to.
			b.Toggle(view.limitToggle.button, () => GameMB.StoragePrefsService.IsLimitActive(view.good.name), () => ControlLabels.RowLabel(view.limitToggle));
			b.TextField(view.inputField, () => ControlLabels.RowLabel(view.inputField));
			b.Toggle(view.trackedToggle).SaysTracked(() => GameMB.StoragePrefsService.IsTracked(view.good));
			b.Close(view.cancelButton);
		}
	}

	/// <summary>
	/// The list of buildings the build menu shows for a category. Its title is the category. Each
	/// building is its slot's own button: Enter is the left click (the game then starts placing
	/// it and closes the list), Backspace the right click, Space the building's details. A building
	/// the game will not build says "disabled" and why; Enter there gets the game's failed sound
	/// and the reason again. Escape is the list's own back handler.
	/// </summary>
	public sealed class BuildingListScreen: TooltipScreen<BuildingsSmallListTooltip> {
		public override int Layer => Layers.Panel;
		// Picking a building starts placing it, which is the map's business: when the list goes,
		// the keyboard goes to the map, not back to the HUD control that opened the list.
		public override bool IsPlayerWindow => true;

		protected override bool IsShown(BuildingsSmallListTooltip view) => view.isShown && view.gameObject.activeInHierarchy;
		protected override string Title(BuildingsSmallListTooltip view) => view.model != null ? view.model.displayName.Text : null;

		protected override void Build(GraphBuilder b, BuildingsSmallListTooltip view) {
			foreach (var slot in view.slots) {
				if (!GraphBuilderControls.Shown(slot) || !slot.HasModel()) continue;
				var node = b.Button(slot.button, () => slot.model.displayName.Text).WithThing(() => slot.model);
				// The slot only greys its picture: its button stays usable and answers with a sound.
				node.With(GraphNodes.DisabledPart(() => !Press.Usable(slot.button) || slot.model.CanConstruct()));
				if (GraphBuilderControls.Shown(slot.counter)) node.WithValue(() => slot.counter.text);
				node.With(new NodeAnnouncement(() => Blocked(slot)));
				var press = node.OnActivate;
				node.OnActivate = () => {
					string blocked = Blocked(slot); // asked first: a taken click closes the list
					press();
					if (blocked != null) Tts.Speak(blocked, interrupt: true);
				};
			}
		}

		// Why the game will not build it (its limit is reached), or null.
		private static string Blocked(BuildingSlot slot)
			=> slot.model.CanConstruct() ? null : slot.model.GetConstructionBlockDesc() ?? Loc.T("common.press.unavailable");
	}
}
