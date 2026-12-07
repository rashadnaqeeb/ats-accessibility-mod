using System;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.View.HUD;
using Eremite.WorldMap.UI;
using Eremite.WorldMap.UI.Perks;
using UnityEngine;

namespace ATSAccessibility.Screens.WorldMap {
	// The world map HUD's Tab stops. Each declares the game's live HUD views afresh on every
	// render; a line that is a button in the game is one here, and Enter clicks it.

	/// <summary>What waits for the player: the Royal Resupply rewards still to pick. Absent while
	/// nothing waits.</summary>
	internal static class WaitingStop {
		public const string Key = "waiting";

		public static void Build(GraphBuilder b) {
			var rewards = WorldViews.Get<ModifiersRewardsPopupButton>();
			if (rewards == null || !GraphBuilderControls.Shown(rewards.button)) return;
			b.PushContext(Loc.T("worldmap.waiting.name"));
			b.Button(rewards.button, () => Loc.T("worldmap.resupply.title"))
				.WithValue(() => MB.WorldStateService.Cycle.modifierRewardsToCollect.ToString());
			b.PopContext();
		}
	}

	/// <summary>The cycle: the year and what is left of it, the header the game shows when the
	/// storm is due, the settlements of this cycle as the calendar marks them, the button that
	/// ends the cycle, and the cycle's effects.</summary>
	internal static class CycleStop {
		public const string Key = "cycle";

		public static void Build(GraphBuilder b) {
			var calendar = WorldViews.Get<WorldCalendarDisplay>();
			if (calendar == null || !GraphBuilderControls.Shown(calendar)) return;
			b.PushContext(Loc.T("worldmap.cycle.name"));
			b.Line(calendar, WorldReadouts.Cycle).WithDetails(Details.OfControl(calendar.barTrigger));
			b.Text(calendar.finishHeader);
			foreach (var slot in calendar.citiesSlots) City(b, slot);
			City(b, calendar.finalGameSlot);
			b.Button(calendar.finishButton, EndLabel).WithDetails(Details.OfControl(calendar.finishButtonTrigger));
			b.PopContext();
		}

		// In the Queen's Hand trial the same button gives the trial up.
		private static string EndLabel() => MB.IsIronman
			? GameData.Text("GameUI_GameMenu_AbandonIronman_PopupHeader")
			: Loc.T("worldmap.cycle.end");

		// A settlement on the calendar: its name, and whether it was won or lost.
		private static void City(GraphBuilder b, WorldCalendarCitySlot slot) {
			if (slot == null) return;
			b.Line(slot, () => Loc.T(slot.wonContent.activeSelf ? "worldmap.cycle.city_won" : "worldmap.cycle.city_lost",
				new { name = slot.nameText.text }));
		}
	}

	/// <summary>The cycle's effects (the game's CyclePerksHUD): perks with their stacks, and
	/// abilities with their charges. Absent while there are none.</summary>
	internal static class EffectsStop {
		public const string Key = "effects";

		public static void Build(GraphBuilder b) {
			var hud = WorldViews.Get<CyclePerksHUD>();
			if (hud == null || !GraphBuilderControls.Shown(hud)) return;
			b.PushContext(Loc.T("worldmap.effects.name"));
			foreach (var slot in hud.slots) {
				if (slot == null || slot.state == null) continue;
				b.Line(slot, () => Spoken.Join(Details.NameOf(slot.model),
						slot.state.stacks > 1 ? Loc.T("worldmap.effects.stacks", new { count = slot.state.stacks }) : null))
					.WithDetails(Details.Of(() => slot.state));
			}
			foreach (var slot in hud.abilitiesSlots) {
				if (slot == null || slot.state == null) continue;
				b.Line(slot, () => Spoken.Join(Details.NameOf(slot.model),
						GameData.Text("WorldUI_CyclePerksHUD_ChargesLeft", slot.state.charges)))
					.WithDetails(Details.Of(() => slot.model));
			}
			// The game folds a long list behind this button.
			if (hud.expandButton != null)
				b.Toggle(hud.expandButton.button, () => hud.expandButton.IsExpanded.Value, () => Loc.T("worldmap.effects.all"));
			b.PopContext();
		}
	}

	/// <summary>The seals: the fragments held, and the highest seal reforged where the HUD
	/// shows it.</summary>
	internal static class SealsStop {
		public const string Key = "seals";

		public static void Build(GraphBuilder b) {
			var seals = WorldViews.Get<SealsHUD>();
			bool shown = seals != null && GraphBuilderControls.Shown(seals.fragments);
			HighestWonSealHUD highest = null;
			foreach (var view in WorldViews.All<HighestWonSealHUD>())
				if (GraphBuilderControls.Shown(view)) highest = view;
			if (!shown && highest == null) return;

			b.PushContext(Loc.T("worldmap.seals.name"));
			if (shown)
				b.Line(seals.fragments, () => WorldReadouts.Fragments(seals.fragments.counter.text))
					.WithDetails(Details.OfControl(seals.fragments));
			if (highest != null) {
				var view = highest;
				b.Line(view, () => Loc.T("worldmap.seals.highest", new { name = view.nameText.text }))
					.WithDetails(Details.OfControl(view.trigger));
			}
			b.PopContext();
		}
	}

	/// <summary>The citadel resources the currencies bar shows, each with its good's details.</summary>
	internal static class CurrenciesStop {
		public const string Key = "currencies";

		public static void Build(GraphBuilder b) {
			var bar = WorldViews.Get<WorldCurrenciesBar>();
			if (bar == null || !GraphBuilderControls.Shown(bar)) return;
			b.PushContext(Loc.T("worldmap.currencies.name"));
			foreach (var slot in bar.slots) b.Currency(slot);
			b.PopContext();
		}
	}

	/// <summary>The tutorials list (WorldTutorialsHUD): the button that folds it away, and while
	/// it is unfolded each tutorial, with "completed" where the game marks it. Enter on one asks
	/// the game's own question before it starts. The Queen's Hand trial has no such list.</summary>
	internal static class TutorialsStop {
		public const string Key = "tutorials";

		public static void Build(GraphBuilder b) {
			var hud = WorldViews.Get<WorldTutorialsHUD>();
			if (hud == null || MB.IronmanService.IsIronmanMode || !GraphBuilderControls.Shown(hud.button)) return;
			b.PushContext(Loc.T("worldmap.tutorials.name"));
			b.Toggle(hud.button, () => hud.IsShown, () => Loc.T("worldmap.tutorials.list"));
			if (hud.IsShown)
				foreach (var slot in hud.slots) {
					if (slot == null) continue;
					b.Button(slot.button, () => slot.label.text)
						.WithValue(() => slot.completedMarker.activeSelf ? Loc.T("worldmap.tutorials.completed") : null)
						.WithDetails(Details.OfControl(slot.trigger))
						.WithRefusal(() => slot.button.interactable ? null : slot.GetTooltipDesc());
				}
			b.PopContext();
		}
	}

	/// <summary>The HUD's buttons that open something: the citadel, and the windows the game
	/// puts beside the map. A locked one says the game's own reason.</summary>
	internal static class WindowsStop {
		public const string Key = "windows";

		public static void Build(GraphBuilder b) {
			b.PushContext(Loc.T("worldmap.windows.name"));
			foreach (var view in WorldViews.All<EnterCitadelButton>())
				Window(b, view.button, "worldmap.windows.citadel");
			foreach (var view in WorldViews.All<CapitalUpgradesPopupButton>()) {
				var upgrades = view;
				Window(b, view.button, "worldmap.windows.upgrades")
					.WithValue(() => upgrades.indicator != null && GraphBuilderControls.Shown(upgrades.indicator) ? upgrades.indicator.text : null);
			}
			foreach (var view in WorldViews.All<CapitalGoalsButton>()) {
				var deeds = view;
				Window(b, view.button, "worldmap.windows.deeds")
					.WithValue(() => deeds.amountCounter != null && GraphBuilderControls.Shown(deeds.amountCounter)
						? Loc.T("worldmap.windows.deeds.ready", new { count = deeds.amountCounter.text })
						: null)
					.WithRefusal(() => deeds.button.interactable ? null : deeds.GetTooltipDesc());
			}
			foreach (var view in WorldViews.All<GamesHistoryPopupButton>())
				Window(b, view.button, "worldmap.windows.history");
			foreach (var view in WorldViews.All<DailyChallengePopupButton>()) {
				var daily = view;
				Window(b, view.button, "worldmap.windows.daily")
					.WithRefusal(() => daily.button.interactable ? null : daily.GetTooltipDesc());
			}
			foreach (var view in WorldViews.All<CustomGamePopupButton>()) {
				var training = view;
				Window(b, view.button, "worldmap.windows.training")
					.WithRefusal(() => training.button.interactable ? null : training.GetTooltipDesc());
			}
			b.PopContext();
		}

		// A window's button under the name the game gives it (its text or its tooltip), else the
		// mod's own word for it.
		private static NodeVtable Window(GraphBuilder b, Component button, string nameKey)
			=> b.Button(button, () => ControlLabels.Of(button) ?? Loc.T(nameKey));
	}
}
