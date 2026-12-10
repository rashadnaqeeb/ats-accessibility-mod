using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.View.HUD;
using Eremite.View.HUD.Goals;
using Eremite.View.HUD.Monitors;
using Eremite.WorldMap.UI;
using Eremite.WorldMap.UI.Perks;

namespace ATSAccessibility.Screens.WorldMap {
	// The world map HUD's Tab stops. Each declares the game's live HUD views afresh on every
	// render; a line that is a button in the game is one here, and Enter clicks it. A part the
	// game hides (the tutorial reveals the HUD piece by piece) is not declared, and a stop with
	// nothing to declare is absent.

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
	/// storm is due, the settlements of this cycle as the calendar marks them, and the button that
	/// ends the cycle.</summary>
	internal static class CycleStop {
		public const string Key = "cycle";

		public static void Build(GraphBuilder b) {
			var calendar = WorldViews.Calendar;
			if (calendar == null || !GraphBuilderControls.Shown(calendar)) return;
			b.PushContext(Loc.T("worldmap.cycle.name"));
			b.Line(calendar, WorldReadouts.Cycle).WithControlDetails(calendar.barTrigger).NoDescription(); // it only repeats the years left
			b.Text(calendar.finishHeader);
			foreach (var slot in calendar.citiesSlots) City(b, slot);
			City(b, calendar.finalGameSlot);
			var end = b.Button(calendar.finishButton, EndLabel).WithControlDetails(calendar.finishButtonTrigger);
			var press = end.OnActivate;
			end.OnActivate = () => {
				string why = Refusal();
				press();
				if (why != null) ControlNodes.Refuse(() => why);
			};
			b.PopContext();
		}

		/// <summary>Why the button does nothing: the Queen's Hand trial is won, and the game takes the
		/// click with its failed sound only. Null otherwise.</summary>
		internal static string Refusal() => MB.IsIronman && MB.IronmanService.IsIronmanWon()
			? GameData.Text("WorldUI_IronmanResult_Header_Won") : null;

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

	/// <summary>The deeds the player tracks (the game's GoalsHUD), each with its progress, under
	/// the panel's own header ("Deeds"). Absent while none is tracked.</summary>
	internal static class GoalsStop {
		public const string Key = "goals";

		public static void Build(GraphBuilder b) {
			var hud = WorldViews.Get<GoalsHUD>();
			if (hud == null || !GraphBuilderControls.Shown(hud.content)) return;
			var title = WorldParts.TextAt(hud.content, "HeaderText");
			b.PushContext(title != null ? title.text : Loc.T("worldmap.goals.name"));
			foreach (var slot in hud.slots) {
				if (slot == null || slot.model == null) continue;
				var goal = slot;
				b.Line(slot, () => goal.objectiveText.text).WithThing(() => goal.model);
			}
			b.PopContext();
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
				var perk = slot;
				b.Line(slot, () => Spoken.Join(WorldParts.CycleEffect(perk.model),
						perk.state.stacks > 1 ? Localization.Plurals.Text("worldmap.effects.stacks", perk.state.stacks, new { count = perk.state.stacks }) : null))
					.WithThing(() => perk.state);
			}
			foreach (var slot in hud.abilitiesSlots) {
				if (slot == null || slot.state == null) continue;
				var ability = slot;
				b.Line(slot, () => Spoken.Join(Details.NameOf(ability.model),
						GameData.Text("WorldUI_CyclePerksHUD_ChargesLeft", ability.state.charges)))
					.WithThing(() => ability.state);
			}
			// The game folds a long list behind this button.
			if (hud.expandButton != null)
				b.Toggle(hud.expandButton.button, () => hud.expandButton.IsExpanded.Value, () => Loc.T("worldmap.effects.all"));
			b.PopContext();
		}
	}

	/// <summary>The seal fragments held, under the name the game's tooltip gives them.</summary>
	internal static class SealsStop {
		public const string Key = "seals";

		public static void Build(GraphBuilder b) {
			var seals = WorldViews.Get<SealsHUD>();
			if (seals == null || !GraphBuilderControls.Shown(seals.fragments)) return;
			b.PushContext(Loc.T("worldmap.seals.name"));
			b.Line(seals.fragments, () => WorldReadouts.Fragments(seals.fragments.counter.text))
				.WithControlDetails(seals.fragments);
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

	/// <summary>The tutorials panel (WorldTutorialsHUD): the button that slides it away, and
	/// while it is out each tutorial, with "completed" where the game marks it, and the
	/// encyclopedia topics the game suggests reading. Enter on a tutorial asks the game's own
	/// question before it starts. Enter on a topic opens it; Backspace dismisses it, as the right
	/// click does. The Queen's Hand trial has no such panel.</summary>
	internal static class TutorialsStop {
		public const string Key = "tutorials";

		public static void Build(GraphBuilder b) {
			var hud = WorldViews.Get<WorldTutorialsHUD>();
			if (hud == null || MB.IronmanService.IsIronmanMode || !GraphBuilderControls.Shown(hud.button)) return;
			b.PushContext(GameData.Text("WorldUI_WorldTutorialsHUD_Header"));
			var about = WorldParts.TextAt(hud.transform, "Content/MainPanel/Desc");
			var node = b.Toggle(hud.button, () => hud.IsShown, () => Loc.T("worldmap.tutorials.list"));
			if (about != null) node.WithText(null, () => about.text);
			// The button only slides the panel off the screen: its objects stay active.
			if (hud.IsShown) {
				foreach (var slot in hud.slots) {
					if (slot == null) continue;
					var tutorial = slot;
					b.Button(slot.button, () => tutorial.label.text)
						.WithValue(() => tutorial.completedMarker.activeSelf ? Loc.T("worldmap.tutorials.completed") : null)
						.WithControlDetails(tutorial.trigger)
						.WithRefusal(() => tutorial.button.interactable ? null : tutorial.GetTooltipDesc());
				}
				Topics(b, hud.GetComponent<TopicsWorldHUD>());
			}
			b.PopContext();
		}

		private static void Topics(GraphBuilder b, TopicsWorldHUD topics) {
			if (topics == null || topics.content == null || !topics.content.activeInHierarchy) return;
			var title = WorldParts.TextAt(topics.content.transform, "Header");
			// The header ends in a colon on screen ("Read More:"), which a spoken name does not need.
			if (title != null) b.PushContext(TextUtil.WithoutColon(title.text));
			foreach (var slot in topics.slots) {
				if (!GraphBuilderControls.Shown(slot) || slot.topic == null) continue;
				var topic = slot;
				// The game fills the same slots again when a topic is dismissed: focus follows the topic.
				b.AddItem(ControlId.Referenced(slot.topic, "worldmap:topic:" + slot.topic.Name),
					ControlNodes.Button(slot.button, () => topic.contentText.text));
			}
			if (title != null) b.PopContext();
		}
	}

	/// <summary>The HUD's buttons that open something: the Smoldering City, the daily and the
	/// training expedition. A locked one says the game's own reason. (The world menu's button is
	/// Escape on the map.)</summary>
	internal static class WindowsStop {
		public const string Key = "windows";

		public static void Build(GraphBuilder b) {
			b.PushContext(Loc.T("worldmap.windows.name"));
			foreach (var view in WorldViews.All<EnterCitadelButton>())
				b.Button(view.button);
			foreach (var view in WorldViews.All<DailyChallengePopupButton>()) {
				var daily = view;
				b.Button(view.button).WithRefusal(() => daily.button.interactable ? null : daily.GetTooltipDesc());
			}
			foreach (var view in WorldViews.All<CustomGamePopupButton>()) {
				var training = view;
				b.Button(view.button).WithRefusal(() => training.button.interactable ? null : training.GetTooltipDesc());
			}
			b.PopContext();
		}
	}
}
