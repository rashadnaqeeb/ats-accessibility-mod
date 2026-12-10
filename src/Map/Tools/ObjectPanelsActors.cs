using System;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings;
using Eremite.Characters.UI;
using Eremite.Characters.Villagers;
using Eremite.Tutorial.Views;
using UnityEngine;
using UnityEngine.UI;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// A villager: name and species, profession, what the villager is doing, resolve; the
	/// buttons that show the villager, the workplace and the house on the map; then the panel's
	/// five groups of resolve effects (needs, species, global, others positive, others negative),
	/// each a Tab stop under the game's own header.
	/// </summary>
	internal sealed class VillagerPanelScreen: ObjectPanelScreen<VillagerPanel> {
		protected override UnityEngine.Object Current(VillagerPanel panel) => VillagerPanel.current;

		protected override void Build(GraphBuilder b, VillagerPanel panel) {
			b.BeginStop("main");
			// The species and the Twitch faction are shown as icons beside the name.
			PanelParts.Title(b, panel.nameText, () => VillagerPanel.current)
				.WithValue(() => VillagerPanel.current != null ? VillagerPanel.current.raceModel.displayName.Text : null, live: false)
				.WithValue(() => panel.factionParentIcon != null && panel.factionParentIcon.activeInHierarchy
					? MB.Settings.twitchConfig.townFaction.displayName.Text : null, live: false);
			b.Text(panel.professionText);
			ActorParts.Task(b, panel.statusPanel);
			var resolve = panel.resolveCounter;
			if (GraphBuilderControls.Shown(resolve))
				b.Line(resolve, () => Loc.T("maptools.panel.resolve")).WithValue(() => resolve.counter.text)
					.WithDetails(Details.Of(() => VillagerPanel.current));

			// The three picture buttons, named by their tooltips. Workplace and house move the
			// camera there and open that building's panel.
			b.BeginStop("buttons");
			b.Button(panel.targetUnitButton);
			ActorParts.BuildingButton(b, panel.targetWorkplaceButton,
				() => VillagerPanel.current != null ? PanelParts.BuildingOf(VillagerPanel.current.state.workId) : null,
				() => Loc.T("maptools.panel.no_workplace"));
			ActorParts.BuildingButton(b, panel.targetHouseButton, () => House(VillagerPanel.current), () => Loc.T("maptools.panel.no_house"));

			Effects(b, "needs", panel.needsEffectsSlots);
			Effects(b, "species", panel.racialEffectsSlots);
			Effects(b, "global", panel.globalEffectsSlots);
			// The villager's perks share the two "others" groups with the effects.
			Effects(b, "positive", panel.otherPositiveEffectsSlots);
			Effects(b, "negative", panel.otherNegativeEffectsSlots);
		}

		private static Building House(Villager villager) {
			if (villager == null || villager.state.house <= 0) return null;
			return GameMB.BuildingsService.Houses.TryGetValue(villager.state.house, out var house) && house != null ? house : null;
		}

		// One group of slots, in the order the panel lays them out: resolve effects, the perks
		// the group also holds, and the tutorial's "locked for now" note.
		private static void Effects(GraphBuilder b, string key, System.Collections.Generic.List<ResolveEffectSlot> slots) {
			if (slots.Count == 0 || slots[0] == null) return;
			var block = slots[0].transform.parent;
			PanelParts.Block(b, key, block, () => {
				foreach (Transform child in block) {
					var effect = child.GetComponent<ResolveEffectSlot>();
					if (effect != null) {
						Effect(b, effect);
						continue;
					}
					var perk = child.GetComponent<VillagerPerkSlot>();
					if (perk != null) {
						Perk(b, perk);
						continue;
					}
					var note = child.GetComponent<TutorialObject>();
					if (note != null && GraphBuilderControls.Shown(note))
						foreach (var text in note.GetComponentsInChildren<TMPro.TMP_Text>(false)) b.Text(text);
				}
			});
		}

		// A resolve effect with what it adds to the villager's resolve. A need the villager lacks
		// is grey and shows no number.
		private static void Effect(GraphBuilder b, ResolveEffectSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.effect == null) return;
			b.Line(slot, () => slot.effect.displayName.Text)
				.WithValue(() => string.IsNullOrWhiteSpace(slot.counter.text) ? Loc.T("maptools.panel.unmet") : slot.counter.text)
				.WithThing(() => slot.effect);
		}

		// A perk of the villager's, with the count the panel shows beside it ("x2").
		private static void Perk(GraphBuilder b, VillagerPerkSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.model == null) return;
			b.Line(slot, () => slot.model.displayName.Text)
				.WithValue(() => GraphBuilderControls.Shown(slot.counter) ? slot.counter.text : null, live: false)
				.WithThing(() => slot.model);
		}
	}

	/// <summary>
	/// An automaton (the hauling cart): name, the profession of its workplace, what it is
	/// doing, its description; the buttons that show it and its workplace on the map.
	/// </summary>
	internal sealed class AutomatonPanelScreen: ObjectPanelScreen<AutomatonPanel> {
		protected override UnityEngine.Object Current(AutomatonPanel panel) => panel.automaton;

		protected override void Build(GraphBuilder b, AutomatonPanel panel) {
			b.BeginStop("main");
			PanelParts.Title(b, panel.nameText, () => panel.automaton);
			b.Text(panel.professionText);
			ActorParts.Task(b, panel.statusPanel);
			// The panel's own task text is the status panel's in the prefab; read it only if not.
			if (panel.statusPanel == null || panel.descText != panel.statusPanel.desc) b.Text(panel.descText);
			b.Text(panel.cartDescText);

			b.BeginStop("buttons");
			b.Button(panel.targetUnitButton);
			ActorParts.BuildingButton(b, panel.targetWorkplaceButton,
				() => panel.automaton != null ? PanelParts.BuildingOf(panel.automaton.state.workId) : null,
				() => Loc.T("maptools.panel.no_workplace"));
		}
	}

	/// <summary>The parts the villager and automaton panels share.</summary>
	internal static class ActorParts {
		/// <summary>The status line: what the actor is doing, the good it shows beside it, and
		/// the progress bar while it fills. Read on arrival only: it changes all the time.</summary>
		public static void Task(GraphBuilder b, ActorStatusPanel status) {
			if (status == null) return;
			b.Text(status.desc)
				.WithValue(() => GraphBuilderControls.Shown(status.goodSlot) ? Spoken.Good(status.goodSlot) : null, live: false)
				.WithValue(() => Progress(status.progressBar), live: false)
				.WithDetails(Details.Of(() => GraphBuilderControls.Shown(status.goodSlot) ? (object)status.goodSlot.good : null));
		}

		private static string Progress(Image bar) {
			if (!GraphBuilderControls.Shown(bar)) return null;
			return Loc.T("common.value.percent", new { value = Mathf.RoundToInt(bar.fillAmount * 100f) });
		}

		/// <summary>A picture button that shows a building on the map and opens its panel, named by
		/// its tooltip, with the building's name as its value. Space reads the building's page. The
		/// game greys it while there is no such building; <paramref name="none"/> says so.</summary>
		public static void BuildingButton(GraphBuilder b, Button button, Func<Building> building, Func<string> none) {
			b.Button(button)
				.WithValue(() => {
					var target = building();
					return target != null ? target.DisplayName : null;
				}, live: false)
				.WithDetails(Details.Of(() => building()))
				.WithRefusal(() => building() == null ? none() : null);
		}
	}
}
