using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Model;
using Eremite.Model.State;
using Eremite.Services;
using Eremite.View.HUD;
using Eremite.View.HUD.Goals;
using Eremite.View.HUD.Hostility;
using Eremite.View.HUD.Monitors;
using Eremite.View.HUD.Orders;
using Eremite.View.HUD.Rainpunk;
using Eremite.View.HUD.Reputation;
using Eremite.View.HUD.SeasonConditions;
using Eremite.View.HUD.Woodcutters;
using UnityEngine;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// The HUD's third stop: how the settlement stands. Reputation and the queen's impatience (the
	/// two halves of the game's bar, in the words of their own tooltips), hostility, the season
	/// and the time left in it, and the smaller gauges the HUD shows when they apply: difficulty,
	/// corruption, the water tanks, the woodcutters. Then five lists that start collapsed: the
	/// game's alerts, forest mysteries, what the land offers (under the biome's name), the
	/// settlement's effects, and cornerstones and perks.
	///
	/// A line that is a button in the game is one here, and Enter clicks it. Space reads the
	/// details of anything.
	/// </summary>
	internal static class StatusStop {
		public const string Key = "status";

		private static readonly ControlId AlertsId = ControlId.Structural("settlement:status:alerts");
		private static readonly ControlId MysteriesId = ControlId.Structural("settlement:status:mysteries");
		private static readonly ControlId LandId = ControlId.Structural("settlement:status:land");
		private static readonly ControlId EffectsId = ControlId.Structural("settlement:status:effects");
		private static readonly ControlId PerksId = ControlId.Structural("settlement:status:perks");

		/// <summary>Shift+M: land on the forest mysteries, opened. False when the HUD shows none.</summary>
		internal static bool GoToMysteries() {
			if (!AnyMystery()) return false;
			_openMysteries = true; // the next build opens the group, as if the player had
			Navigation.FocusNode(MysteriesId);
			return true;
		}

		/// <summary>Shift+W: land on the woodcutters button. False when the HUD does not show it.</summary>
		internal static bool GoToWoodcutters() {
			var hud = HudViews.Get<WoodcuttersHUD>();
			if (hud == null || !GraphBuilderControls.Shown(hud) || !GraphBuilderControls.Shown(hud.button)) return false;
			Navigation.FocusNode(ControlNodes.Id(hud.button));
			return true;
		}

		private static bool _openMysteries;

		public static void Build(GraphBuilder b) {
			b.PushContext(Loc.T("settlement.status.name"));
			Reputation(b);
			Hostility(b);
			Calendar(b);
			Gauges(b);
			Goals(b);
			Alerts(b);
			Mysteries(b);
			Land(b);
			Effects(b);
			Perks(b);
			b.PopContext();
		}

		// ---- reputation and impatience ----

		// The bar's two halves each carry a tooltip whose header is the label with the live
		// numbers ("Reputation 3.5/14") and whose text is the change per minute.
		private static void Reputation(GraphBuilder b) {
			var halves = HudViews.All<ReputationBarTooltipTrigger>();
			foreach (bool positive in new[] { true, false })
				foreach (ReputationBarTooltipTrigger half in halves) {
					if (half.positive != positive || !GraphBuilderControls.Shown(half)) continue;
					b.Line(half, () => half.GetHeader()).WithDetails(Details.OfText(() => half.GetHeader(),
						() => half.positive ? half.GetDesc() + "\n" + ReputationFacts() : half.GetDesc()));
				}

			// The countdown the game starts when impatience is full.
			var grace = HudViews.Get<GracePeriodTimer>();
			if (grace != null)
				b.Line(grace, () => Loc.T("settlement.status.grace", new { time = Duration(GameMB.StateService.GameObjectives.gracePeriodLeft) }));
		}

		// Where the reputation so far came from, and the markers on the bar: the reputation that
		// brings each coming blueprint, and each charge of the Forsaken Altar.
		private static string ReputationFacts() {
			var lines = new List<string>();
			From(lines, ReputationChangeSource.Order, "ReputationSource_Orders");
			From(lines, ReputationChangeSource.Resolve, "ReputationSource_Resolve");
			From(lines, ReputationChangeSource.Relics, "ReputationSource_Relics");
			int win = GameMB.ReputationService.GetReputationToWin();
			var blueprints = new List<int>();
			for (int i = 1; i < win; i++)
				if (i > GameMB.ReputationService.Reputation.Value && GameMB.ReputationRewardsService.HasRewardFor(i)) blueprints.Add(i);
			if (blueprints.Count > 0) lines.Add(Loc.T("settlement.status.next_blueprint", new { reputation = string.Join(", ", blueprints) }));
			var altar = new List<int>();
			// A charge reached and not yet used stays marked.
			if (GameMB.EffectsService.IsAltarActive())
				for (int i = GameMB.StateService.Altar.lastPickedCharge + 1; i < win; i++)
					if (GameMB.AltarService.HasChargeFor(i)) altar.Add(i);
			if (altar.Count > 0) lines.Add(Loc.T("settlement.status.next_altar", new { altar = GameData.Text("Building_Altar_Name"), reputation = string.Join(", ", altar) }));
			if (GameMB.GameSealService.IsSealedBiome()) lines.Add(GameData.Text("GameUI_ReputationBar_SealedBiomeMarker_Tooltip_Desc"));
			return string.Join("\n", lines);
		}

		private static void From(List<string> lines, ReputationChangeSource source, string gameKey) {
			float gained = GameMB.ReputationService.GetReputationGainedFrom(source);
			if (gained > 0f)
				lines.Add(Loc.T("settlement.status.reputation_from", new { amount = QuickReadouts.Number(gained), source = GameData.Text(gameKey) }));
		}

		/// <summary>The reputation at which the Forsaken Altar next gets a charge, as the bar marks
		/// it, or 0 when there is none left.</summary>
		internal static int NextAltarCharge() {
			int from = Math.Max(GameMB.StateService.Altar.lastPickedCharge, (int)GameMB.ReputationService.Reputation.Value) + 1;
			for (int i = from; i < GameMB.ReputationService.GetReputationToWin(); i++)
				if (GameMB.AltarService.HasChargeFor(i)) return i;
			return 0;
		}

		// ---- hostility ----

		private static void Hostility(GraphBuilder b) {
			var hud = HudViews.Get<HostilityHUD>();
			if (hud == null) return;
			// The game's own "Hostility level 2". The level is live: a level gained under the focus
			// is spoken. The points move all the time and are read on arrival only.
			b.Button(hud.button, () => Details.NameOf(HostilityDetails.Now))
				.WithLiveName()
				.With(new NodeAnnouncement(() => Loc.T("settlement.status.points", new {
					points = GameMB.HostilityService.Points.Value,
					next = GameMB.HostilityService.GetPointsForNextLevel(),
				}), kind: AnnouncementKinds.Value))
				.WithDetails(Details.Of(HostilityDetails.Now));
		}

		// ---- season and time ----

		private static void Calendar(GraphBuilder b) {
			var calendar = HudViews.Get<CalendarDisplay>();
			if (calendar == null) return;
			b.Line(calendar, SeasonLine)
				// A season the game holds back (an effect blocks the change) says so, in the words
				// of the lock's own tooltip.
				.With(new NodeAnnouncement(() => SeasonLocked(calendar) ? calendar.GetLockTooltipDesc() : null))
				// The calendar's tooltip ends in "... starts in:" and shows the time beside it.
				.WithDetails(Details.OfText(() => calendar.GetTooltipText() + " " + Duration(GameMB.CalendarService.GetTimeTillNextSeasonChange()),
					() => Spoken.Join(SeasonLocked(calendar) ? calendar.GetLockTooltipDesc() : null, NextCornerstone())));
		}

		// The date of the next cornerstone pick: the first the biome has after today.
		internal static SeasonRewardModel NextCornerstones() {
			GameDate today = GameMB.CalendarService.GameDate;
			SeasonRewardModel next = null;
			foreach (SeasonRewardModel reward in GameMB.Biome.seasons.SeasonRewards)
				if (reward.Date > today && (next == null || reward.Date < next.Date)) next = reward;
			return next;
		}

		private static string NextCornerstone() {
			var next = NextCornerstones();
			return next == null ? null : Loc.T("settlement.status.next_cornerstone", new { season = next.season.Localize(), year = next.year });
		}

		private static bool SeasonLocked(CalendarDisplay calendar) => GraphBuilderControls.Shown(calendar.lockTooltipTrigger);

		/// <summary>"Drizzle, 1 minutes 35 seconds remaining, Year 2".</summary>
		internal static string SeasonLine() {
			var service = GameMB.CalendarService;
			return Loc.T("settlement.status.season", new {
				season = service.Season.Localize(),
				year = service.Year,
				time = Duration(service.GetTimeTillNextSeasonChange()),
			});
		}

		/// <summary>A length of time in words. The HUD's clocks tick every second, so these lines
		/// are read when asked for and never as a live value.</summary>
		internal static string Duration(float seconds) {
			int total = Mathf.Max(0, Mathf.CeilToInt(seconds));
			return Localization.Durations.Words(0, total / 60, total % 60);
		}

		// ---- the smaller gauges ----

		private static void Gauges(GraphBuilder b) {
			var difficulty = HudViews.Get<DifficultyHUD>();
			if (difficulty != null)
				b.Line(difficulty, () => Loc.T("settlement.status.difficulty", new { name = GameMB.BiomeService.Difficulty.GetDisplayName() }))
					.WithControlDetails(difficulty.trigger);

			// Corruption: shown where blight is on. The game's click goes to a blight post, or to
			// the build menu's category for one.
			var blight = HudViews.Get<BlightHUD>();
			if (blight != null && GraphBuilderControls.Shown(blight))
				// With Shift held the game's click stops every rainpunk engine instead; the game reads
				// the real key, so Shift and Enter does it, as the button's own tooltip says.
				b.Button(blight.corruptionButton, () => Loc.T("settlement.status.corruption", new { percent = blight.corruptionText.text }));

			// One bar per kind of rainwater. The game's click goes to the pump that draws it.
			var tanks = HudViews.Get<RainpunkHUD>();
			if (tanks != null && GraphBuilderControls.Shown(tanks))
				foreach (WaterTankHUDBar bar in tanks.bars) {
					if (!GraphBuilderControls.Shown(bar) || bar.water == null) continue;
					var tank = b.Button(bar.button, () => bar.GetTooltipHeader())
						.WithValue(() => Loc.T("settlement.status.tank", new {
							amount = GameMB.RainpunkService.CountWaterLeft(bar.water),
							capacity = GameMB.RainpunkService.CountTanksCapacity(bar.water),
						}), live: false);
					// With no pump for this water the game's click does nothing at all: say so.
					Action click = tank.OnActivate;
					tank.OnActivate = () => {
						if (bar.GetMatchingExtractor() == null && !MB.InputService.IsTriggering(MB.InputConfig.InputModifierMore)) {
							MB.SoundsManager.PlayButtonSound(); // the bar still takes the click
							ControlNodes.Refuse(() => Loc.T("settlement.status.tank.no_pump"));
						}
						else click?.Invoke();
					};
				}

			// The woodcutters button: a left click takes every woodcutter off, a right click puts
			// one on. The line says so, because Enter here undoes a lot at once.
			var woodcutters = HudViews.Get<WoodcuttersHUD>();
			if (woodcutters != null && GraphBuilderControls.Shown(woodcutters))
				b.Button(woodcutters.button, () => Woodcutters(woodcutters))
					.WoodcutterClicks(woodcutters)
					.WithResult(() => Woodcutters(woodcutters))
					// The button's axe turns red when one more would raise the hostility level. Live, so
					// it is said when it turns red under the focus, as hostility rises.
					.With(new NodeAnnouncement(() => Red(woodcutters), live: true))
					.With(GraphNodes.TooltipPart(() => WoodcuttersHint()))
					// The game's tooltip explains the button by mouse buttons: the mod's own words.
					.WithDetails(Details.OfText(() => Woodcutters(woodcutters), () => WoodcuttersHint()));
		}

		// The game takes both clicks, and answers one it cannot carry out only with its failed
		// sound (WoodcuttersHUD.OnClick, OnRightClick): say why. The right click says the count after.
		private static NodeVtable WoodcutterClicks(this NodeVtable node, WoodcuttersHUD hud) {
			node.OnActivate = () => {
				bool none = hud.CountWoodcutters() <= 0;
				ControlNodes.Click(hud.button, dead: none, () => Loc.T("settlement.status.woodcutters.none"));
			};
			node.OnSecondary = () => {
				string why = GameMB.VillagersService.GetDefaultProfessionAmount() <= 0 ? Loc.T("maptools.workers.no_free")
					: hud.CountWoodcutters() >= hud.CountWorkplaces() ? Loc.T("settlement.status.woodcutters.full") : null;
				ControlNodes.RightClick(hud.button, dead: why != null, () => why);
			};
			// The right click's answer says whether the axe is red now, so assigning one at a time
			// stops at the right count.
			node.SecondaryText = ControlNodes.Unrefused(() => Spoken.Join(Woodcutters(hud), Red(hud)));
			return node;
		}

		private static string Red(WoodcuttersHUD hud)
			=> hud.WillNextWoodcutterRaiseHostilityLevel() ? Loc.T("settlement.status.woodcutters.red") : null;

		private static string WoodcuttersHint() => Loc.T("settlement.status.woodcutters.hint", new {
			press = Input.InputManager.KeyOf("ui.activate"), secondary = Input.InputManager.KeyOf("ui.secondary"),
		});

		private static string Woodcutters(WoodcuttersHUD hud) => Loc.T("settlement.status.woodcutters", new {
			count = hud.CountWoodcutters(),
			places = hud.CountWorkplaces(),
		});

		// ---- a world event's goals ----

		// The goals of the world event this settlement belongs to, which the HUD lists under the
		// event's name while there are any.
		private static void Goals(GraphBuilder b) {
			var hud = HudViews.Get<EventGoalsHUD>();
			if (hud == null || !GraphBuilderControls.Shown(hud.content)) return;
			b.PushContext(hud.header.text, Loc.T("common.role.list"));
			foreach (GoalsHUDSlot slot in hud.slots)
				// The HUD strikes a finished goal through, which speech cannot show.
				if (GraphBuilderControls.Shown(slot) && slot.state != null)
					b.Line(slot, () => slot.objectiveText.text)
						.With(new NodeAnnouncement(() => slot.state.rewarded ? Loc.T("settlement.status.goal.done") : null));
			b.PopContext();
		}

		// ---- alerts ----

		// The game's list of alerts and news, a group whose line says how many there are. Enter is
		// the click (the game goes to what the alert is about), Backspace the right click that
		// dismisses one.
		private static void Alerts(GraphBuilder b) {
			var hud = HudViews.Get<MonitorsHUD>();
			if (hud == null || !GraphBuilderControls.Shown(hud) || Count(hud) == 0) return;
			b.BeginGroup(AlertsId, GraphNodes.Group(() => Loc.T("settlement.status.alerts"), searchInside: true)
				.WithValue(() => Count(hud).ToString()));
			if (b.IsExpanded(AlertsId)) {
				foreach (MonitorsHUDSlot slot in hud.slots) Alert(b, slot, slot.alert);
				foreach (MonitorsHUDNewsSlot slot in hud.newsSlots) Alert(b, slot, slot.news);
			}
			b.EndGroup();
		}

		private static int Count(MonitorsHUD hud) {
			int count = 0;
			foreach (MonitorsHUDSlot slot in hud.slots)
				if (GraphBuilderControls.Shown(slot) && slot.alert != null) count++;
			foreach (MonitorsHUDNewsSlot slot in hud.newsSlots)
				if (GraphBuilderControls.Shown(slot) && slot.news != null) count++;
			return count;
		}

		private static void Alert(GraphBuilder b, BaseAlertHUDSlot slot, object shown) {
			if (!GraphBuilderControls.Shown(slot) || shown == null) return;
			var node = ControlNodes.Button(slot.button, () => slot.contentText.text).WithText(null,
				() => shown is Eremite.Services.Monitors.MonitorAlert alert ? Guidance.OperatingTexts.Alert(alert) : slot.GetDescription());
			// The game ignores the right click on an alert that has to stay: say so.
			Action dismiss = node.OnSecondary;
			if (dismiss != null)
				node.OnSecondary = () => {
					if (slot.CanBeDismissed()) dismiss();
					else ControlNodes.Refuse(() => Loc.T("settlement.status.alert.stays"));
				};
			b.AddItem(HudViews.Shown("settlement:status:alert", shown), node);
		}

		// ---- forest mysteries ----

		// The HUD's row of mysteries: those the hostility level has reached, then those to come.
		private static void Mysteries(GraphBuilder b) {
			if (!AnyMystery()) return;
			var hud = HudViews.Get<SeasonEffectsHUD>();
			if (_openMysteries) {
				_openMysteries = false;
				if (!b.IsExpanded(MysteriesId)) b.Open(MysteriesId);
			}
			b.BeginGroup(MysteriesId, GraphNodes.Group(() => Loc.T("settlement.status.mysteries"), searchInside: true));
			if (b.IsExpanded(MysteriesId)) {
				foreach (SeasonSimpleEffectSlot slot in hud.simpleSlots) Mystery(b, slot);
				foreach (SeasonConditionalEffectSlot slot in hud.conditionalSlots) Mystery(b, slot);
				foreach (SeasonSimpleEffectSlot slot in hud.simpleFutureSlots) Mystery(b, slot);
				foreach (SeasonConditionalEffectSlot slot in hud.conditionalFutureSlots) Mystery(b, slot);
			}
			b.EndGroup();
		}

		private static bool AnyMystery() {
			var hud = HudViews.Get<SeasonEffectsHUD>();
			return hud != null && GraphBuilderControls.Shown(hud)
				&& (AnyShown(hud.simpleSlots) || AnyShown(hud.conditionalSlots)
					|| AnyShown(hud.simpleFutureSlots) || AnyShown(hud.conditionalFutureSlots));
		}

		private static bool AnyShown<T>(List<T> slots) where T : Component {
			foreach (T slot in slots)
				if (GraphBuilderControls.Shown(slot)) return true;
			return false;
		}

		private static void Mystery(GraphBuilder b, SeasonSimpleEffectSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.model == null) return;
			b.AddItem(HudViews.Shown("settlement:status:mystery", slot.model), ControlNodes.Button(slot.button, () => slot.model.DisplayName)
				.WithValue(() => When(slot.model, slot.seasonIconParent.activeSelf, slot.IsEffectActive(), slot.levelText.text))
				.With(Kind(() => slot.model))
				.WithThing(() => slot.model));
		}

		private static void Mystery(GraphBuilder b, SeasonConditionalEffectSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.model == null) return;
			b.AddItem(HudViews.Shown("settlement:status:mystery", slot.model), ControlNodes.Button(slot.button, () => slot.model.DisplayName)
				.WithValue(() => When(slot.model, slot.seasonIconParent.activeSelf, slot.IsEffectActive(), slot.levelText.text))
				.With(Kind(() => slot.model))
				.WithThing(() => slot.model));
		}

		// The colour of the slot's frame: a mystery that helps or one that harms.
		private static NodeAnnouncement Kind(System.Func<ISeasonalEffectModel> model) => new NodeAnnouncement(() => {
			ISeasonalEffectModel shown = model();
			return shown == null ? null : Loc.T(shown.IsPositive ? "settlement.status.mystery.positive" : "settlement.status.mystery.negative");
		});

		// What the slot's picture says: lit now, waiting for its season, or waiting for a
		// hostility level (the slot shows the season's icon once the level is reached).
		private static string When(ISeasonalEffectModel model, bool reached, bool active, string level) {
			if (active) return Loc.T("settlement.status.mystery.active");
			if (reached) return Loc.T("settlement.status.mystery.season", new { season = model.Season.Localize() });
			return Loc.T("settlement.status.mystery.hostility", new { level, season = model.Season.Localize() });
		}

		// ---- what the land offers ----

		// The other half of the game's list of conditions: the biome's soil, the goods its deposits
		// give and the goods its trees give.
		private static void Land(GraphBuilder b) {
			if (MB.TutorialService.IsAnyTutorial(GameMB.Biome)) return;
			b.BeginGroup(LandId, GraphNodes.Group(() => GameMB.Biome.displayName.Text, searchInside: true)
				.WithDetails(Details.OfText(() => GameMB.Biome.displayName.Text, () => GameMB.Biome.description.Text)).WithLook(() => GameMB.Biome));
			if (b.IsExpanded(LandId)) {
				b.Line("settlement:status:soil", () => Loc.T("settlement.status.soil", new {
					soil = GameMB.FitnessService.NoGrassOnMap() ? Loc.T("settlement.status.soil.none") : GameMB.Biome.soilGrade.Text }));
				Goods(b, "deposit", "settlement.status.deposits", GameMB.Biome.GetDepositsGoods());
				Goods(b, "tree", "settlement.status.trees", GameMB.Biome.GetTreesGoods());
			}
			b.EndGroup();
		}

		private static void Goods(GraphBuilder b, string kind, string nameKey, IEnumerable<GoodModel> goods) {
			bool open = false;
			foreach (GoodModel good in goods) {
				if (good == null) continue;
				if (!open) b.PushContext(Loc.T(nameKey), Loc.T("common.role.list"));
				open = true;
				b.AddItem(ControlId.Structural("settlement:status:" + kind + ":" + good.Name),
					GraphNodes.Text(() => good.displayName.Text).WithDetails(Details.Of(good)));
			}
			if (open) b.PopContext();
		}

		// ---- effects ----

		// What the game lists as the settlement's conditions: the map's modifiers, the biome's
		// effects, the difficulty's.
		private static void Effects(GraphBuilder b) {
			// The game's own list of them (ConditionsHUD) stays hidden in the tutorials.
			if (MB.TutorialService.IsAnyTutorial(GameMB.Biome)) return;
			b.BeginGroup(EffectsId, GraphNodes.Group(() => Loc.T("settlement.status.effects"), searchInside: true));
			if (b.IsExpanded(EffectsId))
				foreach (EffectModel effect in GameMB.EffectsService.GetAllConditions()) {
					if (effect == null) continue;
					// The name and the amount the effect's icon carries ("Settler's Luck: +3").
					var node = GraphNodes.Text(() => Spoken.Effect(effect)).WithValue(() => EffectFacts.Polarity(effect.IsPositive), live: false);
					node.WithThing(() => effect);
					b.AddItem(ControlId.Referenced(effect, "settlement:status:effect:" + effect.Name), node);
				}
			b.EndGroup();
		}

		// ---- cornerstones and perks ----

		// Everything the HUD's perk row holds, in the game's order.
		private static void Perks(GraphBuilder b) {
			if (!AnyPerk()) return;
			List<PerkState> perks = GameMB.PerksService.SortedPerks;

			b.BeginGroup(PerksId, GraphNodes.Group(() => Loc.T("settlement.status.perks"), searchInside: true));
			if (b.IsExpanded(PerksId))
				foreach (PerkState perk in perks) {
					if (perk.hidden) continue;
					var node = GraphNodes.Text(() => PerkName(perk)).WithValue(() => {
						var effect = GameData.Effect(perk.name);
						return effect != null ? EffectFacts.Polarity(effect) : null;
					}, live: false).WithThing(() => perk).WithShows(() => PerkSlotOf(perk));
					b.AddItem(ControlId.Referenced(perk, "settlement:status:perk:" + perk.name), node);
				}
			b.EndGroup();
		}

		// The perk's icon in the HUD's row, or null while the row does not show it.
		private static UnityEngine.Component PerkSlotOf(PerkState perk) {
			var row = HudViews.Get<Eremite.View.HUD.Perks.PerksHUD>();
			if (row == null) return null;
			foreach (var slot in row.slots)
				if (slot != null && slot.state == perk && slot.gameObject.activeInHierarchy) return slot;
			return null;
		}

		private static bool AnyPerk() {
			// Not while the game hides the row itself (the tutorial reveals the HUD part by part).
			var row = HudViews.Get<Eremite.View.HUD.Perks.PerksHUD>();
			if (row == null || !GraphBuilderControls.Shown(row)) return false;
			foreach (PerkState perk in GameMB.PerksService.SortedPerks)
				if (!perk.hidden) return true;
			return false;
		}

		// The name and the amount the perk's icon carries, and how many times it is held.
		private static string PerkName(PerkState perk) {
			string name = Spoken.Effect(GameData.Effect(perk.name)) ?? Details.NameOf(perk);
			return perk.stacks > 1 ? Localization.Plurals.Text("settlement.status.stacks", perk.stacks, new { name, count = perk.stacks }) : name;
		}
	}
}
