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
	/// The consumption window: what the villagers may eat and use. Two Tab stops of switches. All
	/// species: raw food, a group whose line is the switch for all of it and Right opens each
	/// food, then each good for all species at once, a closed group per category. And the species,
	/// a tree: a species' line is its own "everything" switch, Right opens its categories, and
	/// Right on a category its goods.
	///
	/// Every switch is the popup's own toggle. Backspace on a food or good clicks its picture, which
	/// opens the game's recipes window for it. While an effect blocks consumption control the game
	/// disables every toggle: its text saying so is the first line, and the answer to a press.
	/// </summary>
	public sealed class ConsumptionScreen: PopupScreen<ConsumptionPopup> {
		public ConsumptionScreen() : base(titleKey: "economy.consumption.title", close: p => p.hideButton) { }

		public override object InitialFocusStop => "all";

		protected override void Build(GraphBuilder b, ConsumptionPopup popup) {
			b.BeginStop("all");
			b.Text(popup.lockedText);
			b.PushContext(Loc.T("economy.consumption.all_species"));
			// Raw food first: its line is the switch for all of it, Right opens each food.
			var raw = ControlId.Structural("economy:consumption:raw");
			b.BeginGroup(raw, Explain(popup, ControlNodes.Toggle(popup.rawFoodMasterToggle, () => Loc.T("economy.consumption.raw"))));
			if (b.IsExpanded(raw))
				foreach (var slot in popup.rawFoodToggles) {
					if (!GraphBuilderControls.Shown(slot)) continue;
					var good = MB.Settings.GetGood(slot.good);
					var node = b.Toggle(slot.toggle, () => good.displayName.Text)
						.WithValue(() => Stored(GameMB.StorageService.GetAmount(good.Name)), live: false)
						.WithDetails(Details.Of(good));
					Recipes(Explain(popup, node), slot.button.button);
				}
			b.EndGroup();
			foreach (var category in popup.categoriesSlots) {
				if (!GraphBuilderControls.Shown(category)) continue;
				NeedCategoryModel model = null;
				foreach (var slot in category.slots)
					if (GraphBuilderControls.Shown(slot)) { model = slot.model.category; break; }
				if (model == null) continue;
				// Named from the model: the category's header text is hidden while consumption
				// control is blocked.
				var id = ControlId.Structural("economy:consumption:all:" + model.Name);
				b.BeginGroup(id, GraphNodes.Group(() => model.displayName.Text, searchInside: true));
				if (b.IsExpanded(id))
					foreach (var slot in category.slots) {
						if (!GraphBuilderControls.Shown(slot)) continue;
						var need = slot.model;
						var node = b.Toggle(slot.toggle, () => need.DisplayName)
							// A service is never stored: the game's counter shows 0 for it.
							.WithValue(() => need.requiresInstitution || !need.presentation.IsGoodBased ? null : Stored(need.presentation.GetAmount()), live: false)
							.WithDetails(Details.Of(need));
						Recipes(Explain(popup, node), slot.needSlot.button);
					}
				b.EndGroup();
			}
			b.PopContext();

			b.BeginStop("species").PushContext(Loc.T("economy.consumption.species"), Loc.T("common.role.list"));
			foreach (var slot in popup.racesSlots)
				if (GraphBuilderControls.Shown(slot)) Species(b, popup, slot);
			b.PopContext();
		}

		// A species revealed while the window is open shifts the slots, so the lines are known by
		// species and need, not by slot.
		private static void Species(GraphBuilder b, ConsumptionPopup popup, RaceConsumptionSlot slot) {
			var race = slot.race;
			Func<string> impact = () => Loc.T("economy.consumption.impact", new { current = slot.curretnImpactText.text, max = slot.maxImpactText.text });
			var header = ControlNodes.Toggle(slot.masterToggle, () => race.pluralName.Text)
				// Not live: resolve creeps for a long time after a need is switched.
				.WithValue(() => Resolve(race), live: false)
				.WithValue(impact, live: false)
				.WithDetails(Details.Of(race));
			var id = ControlId.Structural("economy:consumption:race:" + race.Name);
			b.BeginGroup(id, Explain(popup, SayImpact(header, impact)));
			if (b.IsExpanded(id)) Needs(b, popup, slot);
			b.EndGroup();
		}

		private static void Needs(GraphBuilder b, ConsumptionPopup popup, RaceConsumptionSlot slot) {
			string race = slot.race.Name;
			foreach (var category in slot.slots) {
				if (!GraphBuilderControls.Shown(category)) continue;
				NeedCategoryModel model = null;
				foreach (var need in category.slots)
					if (Listed(need)) { model = need.need.category; break; }
				if (model == null) continue;
				var id = ControlId.Structural("economy:consumption:category:" + race + ":" + model.Name);
				b.BeginGroup(id, GraphNodes.Group(() => model.displayName.Text, searchInside: true));
				if (b.IsExpanded(id))
					foreach (var need in category.slots)
						if (Listed(need)) b.AddItem(ControlId.Structural("economy:consumption:need:" + race + ":" + need.need.Name), Need(popup, need));
				b.EndGroup();
			}
		}

		// A good the species neither needs nor eats has a dead toggle and dashes: nothing to say.
		private static bool Listed(NeedConsumptionSlot need) => GraphBuilderControls.Shown(need) && (need.IsFeltNeed() || need.IsSecondary());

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
			return Explain(popup, node);
		}

		private static string Stored(int amount) => Loc.T("economy.stored", new { amount });

		// The slot's resolve counter, whose text tells current from target by an arrow picture. It
		// shows a dash while none of the species lives here.
		private static string Resolve(RaceModel race) {
			if (GameMB.VillagersService.GetRaceAmount(race.Name) == 0) return null;
			int current = GameMB.ResolveService.GetRoundedResolveFor(race.Name);
			int target = GameMB.ResolveService.PreviewTargetResolveFor(race.Name);
			return Spoken.Join(Loc.T("economy.consumption.resolve", new { current }),
				target > current ? Loc.T("settlement.readout.species.rising", new { target })
					: target < current ? Loc.T("settlement.readout.species.falling", new { target }) : null);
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
		private static NodeVtable Explain(ConsumptionPopup popup, NodeVtable node)
			=> node.WithRefusal(() => GraphBuilderControls.Shown(popup.lockedText) ? popup.lockedText.text : null);

		// The picture beside the toggle is a button of its own: the game's recipes window for the good.
		private static void Recipes(NodeVtable node, Component picture)
		{
			node.WithSecondary(() => { if (!Press.Left(picture)) ControlNodes.Refuse(); });
			// The window that opens speaks for itself; the switch has not changed.
			node.SecondaryText = () => null;
		}
	}
}
