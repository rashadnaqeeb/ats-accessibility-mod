using System;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Model;
using Eremite.View.Popups.Consumption;
using UnityEngine;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// The consumption window: what the villagers may eat and use. Three Tab stops of switches: raw
	/// food (all of it, then each food), each good for all species at once, and the species, a tree:
	/// a species' line is its own "everything" switch, Right opens its goods under their categories.
	///
	/// Every switch is the popup's own toggle. Backspace on a food or good clicks its picture, which
	/// opens the game's recipes window for it. While an effect blocks consumption control the game
	/// disables every toggle: its text saying so is the first line, and the answer to a press.
	/// </summary>
	public sealed class ConsumptionScreen: PopupScreen<ConsumptionPopup> {
		public ConsumptionScreen() : base(titleKey: "economy.consumption.title", close: p => p.hideButton) { }

		public override bool IsPlayerWindow => true;

		public override object InitialFocusStop => "raw";

		protected override void Build(GraphBuilder b, ConsumptionPopup popup) {
			b.Windows<Eremite.View.HUD.ConsumptionPopupButton>(popup);

			b.BeginStop("raw");
			b.Text(popup.lockedText);
			b.PushContext(Loc.T("economy.consumption.raw"), Loc.T("common.role.list"));
			Explain(popup, b.Toggle(popup.rawFoodMasterToggle, () => Loc.T("economy.consumption.raw_all")), popup.rawFoodMasterToggle.button);
			foreach (var slot in popup.rawFoodToggles) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var good = MB.Settings.GetGood(slot.good);
				var node = b.Toggle(slot.toggle, () => good.displayName.Text)
					.WithValue(() => Stored(GameMB.StorageService.GetAmount(good.Name)), live: false)
					.WithDetails(Details.Of(good));
				Recipes(Explain(popup, node, slot.toggle.button), slot.button.button);
			}
			b.PopContext();

			b.BeginStop("all").PushContext(Loc.T("economy.consumption.all_species"));
			foreach (var category in popup.categoriesSlots) {
				if (!GraphBuilderControls.Shown(category)) continue;
				bool any = false;
				foreach (var slot in category.slots) {
					if (!GraphBuilderControls.Shown(slot)) continue;
					var need = slot.model;
					// The category's header text is hidden while consumption control is blocked.
					if (!any) b.PushContext(need.category.displayName.Text, Loc.T("common.role.list"));
					any = true;
					var node = b.Toggle(slot.toggle, () => need.DisplayName)
						.WithValue(() => Stored(need.presentation.GetAmount()), live: false)
						.WithDetails(Details.Of(need));
					Recipes(Explain(popup, node, slot.toggle.button), slot.needSlot.button);
				}
				if (any) b.PopContext();
			}
			b.PopContext();

			b.BeginStop("species").PushContext(Loc.T("economy.consumption.species"), Loc.T("common.role.list"));
			foreach (var slot in popup.racesSlots)
				if (GraphBuilderControls.Shown(slot)) Species(b, popup, slot);
			b.PopContext();

			b.BeginStop("buttons");
			b.Close(popup.hideButton);
		}

		// A species revealed while the window is open shifts the slots, so the lines are known by
		// species and need, not by slot.
		private static void Species(GraphBuilder b, ConsumptionPopup popup, RaceConsumptionSlot slot) {
			var race = slot.race;
			Func<string> impact = () => Loc.T("economy.consumption.needs_impact", new { current = slot.curretnImpactText.text, max = slot.maxImpactText.text });
			var header = ControlNodes.Toggle(slot.masterToggle, () => race.pluralName.Text)
				// Not live: resolve creeps for a long time after a need is switched.
				.WithValue(() => Resolve(race), live: false)
				.WithValue(impact, live: false)
				.WithDetails(Details.Of(race));
			b.BeginGroup(ControlId.Structural("economy:consumption:race:" + race.Name), Explain(popup, SayImpact(header, impact), slot.masterToggle.button));
			foreach (var category in slot.slots) {
				if (!GraphBuilderControls.Shown(category)) continue;
				bool any = false;
				foreach (var need in category.slots) {
					// A good the species neither needs nor eats has a dead toggle and dashes: nothing to say.
					if (!GraphBuilderControls.Shown(need) || (!need.IsFeltNeed() && !need.IsSecondary())) continue;
					// A line, not a context: Right on the species goes to its first direct child.
					if (!any) {
						var model = need.need.category;
						b.AddItem(ControlId.Structural("economy:consumption:category:" + race.Name + ":" + model.Name), GraphNodes.Heading(() => model.displayName.Text));
					}
					any = true;
					b.AddItem(ControlId.Structural("economy:consumption:need:" + race.Name + ":" + need.need.Name), Need(popup, need));
				}
			}
			b.EndGroup();
		}

		private static NodeVtable Need(ConsumptionPopup popup, NeedConsumptionSlot slot) {
			var need = slot.need;
			var node = ControlNodes.Toggle(slot.toggle, () => need.DisplayName);
			if (slot.IsFeltNeed()) {
				Func<string> impact = () => Loc.T("economy.consumption.impact", new { current = slot.curretnImpactText.text, max = slot.maxImpactText.text });
				SayImpact(node.WithValue(impact), impact).WithDetails(Details.Of(new RaceNeed(slot.race, need)));
			} else {
				// A food the species does not ask for but eats when hungry. The toggle's own tooltip,
				// which the game switches on for exactly these, explains it: Space reads that.
				node.WithValue(() => Loc.T("economy.consumption.not_needed"));
			}
			return Explain(popup, node, slot.toggle.button);
		}

		private static string Stored(int amount) => Loc.T("economy.stored", new { amount });

		// The slot's resolve counter, whose text tells current from target by an arrow picture. It
		// shows a dash while none of the species lives here.
		private static string Resolve(RaceModel race) {
			if (GameMB.VillagersService.GetRaceAmount(race.Name) == 0) return null;
			int current = GameMB.ResolveService.GetRoundedResolveFor(race.Name);
			int target = GameMB.ResolveService.PreviewTargetResolveFor(race.Name);
			return current == target
				? Loc.T("economy.consumption.resolve", new { current })
				: Loc.T("economy.consumption.resolve_target", new { current, target });
		}

		// Forbidding a need costs resolve, which the game shows by changing the numbers beside the
		// toggle: the answer to the press says them too.
		private static NodeVtable SayImpact(NodeVtable node, Func<string> impact) {
			var state = node.StateText;
			node.StateText = () => {
				string now = state();
				return now == null ? null : Loc.T("economy.consumption.switched", new { state = now, impact = impact() });
			};
			return node;
		}

		// A press while consumption control is blocked is answered with the game's reason.
		private static NodeVtable Explain(ConsumptionPopup popup, NodeVtable node, Component button) {
			var press = node.OnActivate;
			node.OnActivate = () => {
				bool blocked = !Press.CanPress(button) && GraphBuilderControls.Shown(popup.lockedText);
				press();
				if (blocked) Tts.Speak(popup.lockedText.text, interrupt: true);
			};
			return node;
		}

		// The picture beside the toggle is a button of its own: the game's recipes window for the good.
		private static void Recipes(NodeVtable node, Component picture)
		{
			node.WithSecondary(() => { if (!Press.Left(picture)) ControlNodes.Refuse(); });
			// The window that opens speaks for itself; the switch has not changed.
			node.SecondaryText = () => null;
		}
	}
}
