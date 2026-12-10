using ATSAccessibility.Screens.Meta;
using System;
using System.Collections.Generic;
using ATSAccessibility.Map;
using ATSAccessibility.Screens.Choices;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Model;
using Eremite.View.Menu.Pick;
using Eremite.View.UI;
using Eremite.WorldMap.UI;
using Eremite.WorldMap.UI.FieldPanel;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.WorldMap {
	/// <summary>
	/// The game's embark view (EmbarkScreen with its WorldFieldPanel, BuildingsPickScreen and
	/// TownNamePanel), which Enter on a hex one can settle opens. Its name is the biome. Tab
	/// stops, as the view lays them out:
	///
	/// - the field panel's three tabs, Caravans, Summary and Conditions. The game shows one page
	///   at a time and opens on Caravans;
	/// - the page of the picked tab. Caravans: one is picked, Enter picks another. Summary: the
	///   biome, what a win takes and what it pays. Conditions: the forest mysteries to expect,
	///   the effects on the field, what grows and lies there;
	/// - the embark bonuses: the points left, then every good and effect on offer as a switch.
	///   The game shows the offer and the picks as two rows and moves a bonus between them; here
	///   each bonus keeps its place in one list and says "on" while picked;
	/// - setting off: difficulty, the town's name, Embark and the button that zooms back out.
	///
	/// Every press is the view's own control: a tab, a caravan's button, a bonus slot's button,
	/// the difficulty dropdown, the name field, the confirm and cancel buttons.
	/// </summary>
	public sealed class EmbarkingScreen: ViewScreen<EmbarkScreen> {
		protected override EmbarkScreen Locate() => WorldViews.Get<EmbarkScreen>();

		// The view's own flag: set when a field's preview opens, cleared when it is cancelled.
		protected override bool IsShown(EmbarkScreen view) => view.shown;

		protected override string Title(EmbarkScreen view) => view.biomName.text;

		public override IEnumerable<object> LookThings { get { yield return View?.fieldPanel?.field?.Biome; } }

		// Escape is left to the default: the cancel button while the game itself takes Escape there
		// (its BackableButton), and nothing during the tutorial, when the game switches that off.

		protected override void Build(GraphBuilder b, EmbarkScreen view) {
			var panel = view.fieldPanel;
			// The demo has a picker of its own in the same place; both are the game's DifficultyPicker.
			DifficultyPicker picker = MB.Build.isDemo ? (DifficultyPicker)view.demoDifficultyPicker : view.difficultyPicker;
			Tabs(b, panel);
			Caravans(b, panel.caravans);
			Summary(b, panel.summary);
			Conditions(b, panel);
			Bonuses(b, view.pickScreen);
			SettingOff(b, view, picker);
		}

		// "label: value", nothing when there is no value.
		private static string Fact(string label, string value)
			=> string.IsNullOrWhiteSpace(value) ? null : Loc.T("worldmap.fact", new { label, value });

		// ---- the field panel's tabs ----

		private static void Tabs(GraphBuilder b, WorldFieldPanel panel) {
			var tabs = panel.GetComponentInChildren<TabsPanel>(false);
			if (tabs == null || !GraphBuilderControls.Shown(tabs)) return;
			b.BeginStop("tabs");
			foreach (var tab in tabs.buttons) {
				if (!GraphBuilderControls.Shown(tab)) continue;
				b.Tab(tab);
				if (tab.content != null && tab.content.activeSelf) b.SetStart(ControlNodes.Id(tab));
			}
		}

		// ---- the Caravans page ----

		private static void Caravans(GraphBuilder b, CaravanPickPanel caravans) {
			if (!GraphBuilderControls.Shown(caravans)) return;
			b.BeginStop("caravans");
			b.PushContext(GameData.Text("GameUI_BuildingsPickScreen_Caravans"));
			int number = 0;
			foreach (var slot in caravans.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				int index = ++number;
				var caravan = slot;
				b.Choice(slot.button, () => ReferenceEquals(caravans.current, caravan),
						() => Loc.T("worldmap.embark.caravan", new { number = index }))
					.WithValue(() => CaravanContents(caravan))
					.WithDetails((System.Action)(() => Details.OpenPage(doc => CaravanPage(doc, caravan))))
					.WithRefusal(() => ChoiceParts.PollRefusal(WorldMB.WorldPollsService.GetCaravanPickState(), caravans.slots.IndexOf(caravan)));
			}
			foreach (var slot in caravans.lockedSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				b.Button(slot.button, () => Loc.T("worldmap.embark.caravan_locked"));
			}
			b.Poll(caravans.pollPanel);
			b.PopContext();
		}

		// Each thing on the card, then the goods every caravan brings, which the card has in a tooltip.
		private static void CaravanPage(DetailsDoc doc, CaravanPickSlot slot) {
			foreach (var race in slot.raceSlots)
				if (GraphBuilderControls.Shown(race) && race.race != null) doc.Link(race.race, GameData.Villagers(race.counter.text, race.race));
			foreach (var good in slot.state.bonusEmbarkGoods) doc.Link(good);
			foreach (var effect in slot.effectsSlots)
				if (GraphBuilderControls.Shown(effect)) doc.Link(effect.model, Spoken.Effect(effect.model));
			doc.Heading(GameData.Text("WorldUI_CaravansPanel_BaseGoodsTooltip_Header"));
			foreach (var good in slot.state.embarkGoods) doc.Link(good);
		}

		// A caravan as its card shows it: the villagers by species, with the ones not yet known
		// counted, then the goods and effects it brings beyond the usual.
		private static string CaravanContents(CaravanPickSlot slot) {
			var parts = new List<string>();
			int unknown = 0;
			foreach (var race in slot.raceSlots) {
				if (!GraphBuilderControls.Shown(race)) continue;
				if (race.race == null) unknown++;
				else parts.Add(GameData.Villagers(race.counter.text, race.race));
			}
			if (unknown > 0) parts.Add(Loc.T("worldmap.embark.unknown_species", new { count = unknown }));
			parts.Add(Spoken.Goods(slot.goodsSlots));
			parts.Add(Spoken.Effects(slot.effectsSlots));
			return Spoken.Join(parts);
		}

		// ---- the Summary page ----

		private static void Summary(GraphBuilder b, SummaryPanel summary) {
			if (!GraphBuilderControls.Shown(summary)) return;
			b.BeginStop("summary");
			b.Text(summary.descText);
			// Two rows the game keeps switched off in this view; read if it ever shows them.
			b.Line(summary.diffText, () => Fact(GameData.Text("WorldUI_FieldPanel_Difficulty"), summary.diffText.text));
			b.Line(summary.sizeText, () => Fact(GameData.Text("WorldUI_FieldPanel_MapSize"), summary.sizeText.text));
			// What a win takes: the game names both numbers in their tooltips.
			b.Line(summary.reputationTooltipTrigger, () => Fact(summary.GetReputationTooltipHeader(), summary.reputationPoints.text))
				.WithText(summary.GetReputationTooltipHeader, summary.GetReputationTooltipDesc);
			b.Line(summary.reputationPenaltyTooltipTrigger, () => Fact(summary.GetReputationPenaltyTooltipHeader(), summary.reputationPenaltyPoints.text))
				.WithText(summary.GetReputationPenaltyTooltipHeader, summary.GetReputationPenaltyTooltipDesc);
			b.Line(summary.soilText, () => Fact(GameData.Text("WorldUI_FieldPanel_Soil"), summary.soilText.text));

			// What a win pays.
			b.PushContext(GameData.Text("WorldUI_FieldPanel_Rewards"));
			foreach (var slot in summary.metaCurrenciesSlots) b.Currency(slot);
			b.Line(summary.fragmentsSlot, () => WorldReadouts.Fragments(summary.fragmentsSlot.counter.text))
				.WithControlDetails(summary.fragmentsSlot);
			var resupply = summary.negativeModifierRewardsSlot;
			b.Line(resupply, () => Fact(Details.NameOfControl(resupply) ?? Loc.T("worldmap.resupply.title"), resupply.counter.text))
				.WithControlDetails(resupply);
			b.Text(summary.expCounter);
			// A field of the sealed forest: the seal it stands by, and what closing it brings.
			if (summary.sealIcon != null && GraphBuilderControls.Shown(summary.sealIcon))
				b.Line(summary.sealTooltipTrigger, () => SealName(summary))
					.WithText(() => SealName(summary), summary.GetSealDesc)
					.WithLook(() => summary.sealIcon);
			b.PopContext();
		}

		private static string SealName(SummaryPanel summary) {
			var seal = summary.field != null ? HexInfo.At(summary.field.CubicPos)?.NearbySeal : null;
			return seal != null ? seal.displayName.Text : null;
		}

		// ---- the Conditions page ----

		private static void Conditions(GraphBuilder b, WorldFieldPanel panel) {
			if (!GraphBuilderControls.Shown(panel.magnitudeText)) return;
			b.BeginStop("conditions");
			b.Line(panel.magnitudeText, () => Fact(GameData.Text("WorldUI_FieldTooltip_SeasonalConditionsHeader"), Mysteries(panel)));

			b.PushContext(GameData.Text("WorldUI_FieldPanel_FieldEffects"));
			foreach (var slot in panel.fieldEffects) b.Effect(slot).WithValue(() => MetaParts.Polarity(slot.model.IsPositive), live: false);
			foreach (var slot in panel.cycleEffects) b.CycleEffect(slot).WithValue(() => MetaParts.Polarity(slot.model.IsPositive), live: false);
			foreach (var slot in panel.goalsSlots) {
				if (slot == null || slot.goal == null) continue;
				var deed = slot;
				b.Line(slot, () => Loc.T("worldmap.embark.deed", new { name = deed.goal.displayName.Text })).WithThing(() => deed.goal);
			}
			b.PopContext();

			Goods(b, GameData.Text("WorldUI_FieldPanel_Food"), panel.summary.foodSlots);
			Goods(b, GameData.Text("WorldUI_FieldPanel_Resources"), panel.summary.resourceSlots);
		}

		// The forest mysteries the difficulty brings: the game draws them as unknown slots, some
		// good and some bad, with the difficulty's magnitude beside them.
		private static string Mysteries(WorldFieldPanel panel) {
			var difficulty = panel.difficulty;
			if (difficulty == null) return null;
			return Spoken.Join(
				Loc.T("worldmap.embark.mysteries", new {
					positive = difficulty.positiveEffects, negative = difficulty.negativeEffects,
					drizzle = Season.Drizzle.Localize(), storm = Season.Storm.Localize() }),
				panel.magnitudeText.text);
		}

		// The goods a row of the field panel shows as icons, as one line that names them. Space
		// lists them, each opening its own page.
		private static void Goods(GraphBuilder b, string label, List<WorldFieldResourceSlot> slots) {
			WorldFieldResourceSlot first = null;
			foreach (var slot in slots)
				if (GraphBuilderControls.Shown(slot)) { first = slot; break; }
			if (first == null) return;
			b.Line(first.transform.parent, () => {
				var names = new List<string>();
				foreach (var slot in slots)
					if (GraphBuilderControls.Shown(slot) && slot.good != null) names.Add(slot.good.displayName.Text);
				return Fact(label, Spoken.Join(names));
			}).WithControlDetails(first.transform.parent);
		}

		// ---- embark bonuses ----

		// One bonus of either kind, wherever the game now shows it.
		private sealed class Bonus {
			public object State;       // the game's GoodPickState or ConditionPickState
			public Component Button;
			public Func<bool> Picked;  // read from the game's lists at the moment of asking
			public int Kind;           // goods first, as in the view
			public string Group;       // what the game orders the offer by
			public int Cost;
			public int Amount;         // goods only: the same good may be offered in two sizes
			public string Name;
			public Func<string> Label;
			public object Thing;
		}

		private static void Bonuses(GraphBuilder b, BuildingsPickScreen pick) {
			if (!GraphBuilderControls.Shown(pick.basePointsCounter)) return;
			b.BeginStop("bonuses");
			b.PushContext(GameData.Text("GameUI_BuildingsPickScreen_Title"), hint: SectionHints.Of(pick.transform.Find("Content/Picked")));
			b.Line(pick.basePointsCounter, () => BasePoints(pick)).WithControlDetails(pick.basePointsTooltipTrigger);
			var bonus = pick.bonusPointsCounter.transform.parent;
			b.Line(pick.bonusPointsCounter, () => BonusPoints(pick)).WithControlDetails(bonus);

			var bonuses = new List<Bonus>();
			Collect(bonuses, pick.goodsOfferSlots);
			Collect(bonuses, pick.goodsPickedSlots);
			Collect(bonuses, pick.rewardOfferSlots);
			Collect(bonuses, pick.rewardPickedSlots);
			// The game's own order of the offer (BuildingsPickScreen.SortState), with the name to
			// settle ties, so that a bonus stays where it is when it is picked.
			bonuses.Sort((x, y) => {
				int by = x.Kind.CompareTo(y.Kind);
				if (by == 0) by = string.CompareOrdinal(x.Group, y.Group);
				if (by == 0) by = x.Cost.CompareTo(y.Cost);
				if (by == 0) by = x.Amount.CompareTo(y.Amount);
				return by != 0 ? by : string.CompareOrdinal(x.Name, y.Name);
			});
			foreach (var item in bonuses) {
				var it = item;
				b.AddItem(ControlId.Referenced(it.State, "worldmap:embark:bonus:" + it.Kind + ":" + it.Name + ":" + it.Amount),
					ControlNodes.Toggle(it.Button, it.Picked, it.Label)
						.WithValue(() => Localization.Plurals.Text("worldmap.embark.cost", it.Cost, new { count = it.Cost }))
						// The colour of the cost.
						.WithValue(() => it.Picked() ? null : !pick.CanAfford(it.Cost) ? Loc.T("worldmap.embark.too_dear")
							: it.Cost > pick.CalculateBasePointsLeft() ? Loc.T("worldmap.embark.uses_reserve") : null, live: false)
						.WithThing(() => it.Thing)
						.WithResult(() => Loc.T(it.Picked() ? "worldmap.embark.bonus_picked" : "worldmap.embark.bonus_removed",
							new { points = Spoken.Join(BasePoints(pick), pick.bonusPointsCounter.text == "0" ? null : BonusPoints(pick)) }))
						.WithRefusal(() => it.Picked() || pick.CanPickMore() ? null : Localization.Plurals.Text("worldmap.embark.bonus_limit", pick.maxInOffer, new { count = pick.maxInOffer })));
			}
			b.PopContext();
		}

		private static void Collect(List<Bonus> into, List<GoodPickSlot> slots) {
			foreach (var slot in slots) {
				if (!GraphBuilderControls.Shown(slot) || slot.state == null) continue;
				var state = slot.state;
				var model = MB.Settings.GetGood(state.name);
				into.Add(new Bonus {
					State = state,
					Button = slot.button,
					Picked = () => MB.MetaStateService.EmbarkBonuses.goodsPicked.Contains(state),
					Kind = 0,
					Group = (model != null && model.category != null ? model.category.order : 0).ToString("D6"),
					Cost = state.cost,
					Amount = state.amount,
					Name = state.name,
					Label = () => Spoken.Good(new Good(state.name, state.amount)),
					Thing = new Good(state.name, state.amount),
				});
			}
		}

		private static void Collect(List<Bonus> into, List<RewardPickSlot> slots) {
			foreach (var slot in slots) {
				if (!GraphBuilderControls.Shown(slot) || slot.state == null || slot.model == null) continue;
				var state = slot.state;
				var model = slot.model;
				into.Add(new Bonus {
					State = state,
					Button = slot.button,
					Picked = () => MB.MetaStateService.EmbarkBonuses.rewardsPicked.Contains(state),
					Kind = 1,
					Group = model.GetType().Name,
					Cost = state.cost,
					Name = state.name,
					Label = () => Spoken.Effect(model),
					Thing = model,
				});
			}
		}

		// "Embark points: 5", as the first counter shows them.
		private static string BasePoints(BuildingsPickScreen pick)
			=> Fact(Loc.T("worldmap.embark.points"), pick.basePointsCounter.text);

		// The second counter under the name its tooltip gives it.
		private static string BonusPoints(BuildingsPickScreen pick)
			=> Fact(Loc.T("worldmap.embark.bonus_points"), pick.bonusPointsCounter.text);

		// ---- setting off ----

		private static void SettingOff(GraphBuilder b, EmbarkScreen view, DifficultyPicker picker) {
			var pick = view.pickScreen;
			var name = view.namePanel;
			b.BeginStop("setoff");
			b.Difficulty(picker, () => GameData.Text("WorldUI_FieldPanel_Difficulty"));
			b.TextField(name.inputField, () => Loc.T("worldmap.embark.town_name"));
			b.Button(name.randomButton, () => Loc.T("worldmap.embark.random_name"))
				.WithResult(() => name.inputField.text);
			// A field of the sealed forest embarked on before the storm ends the cycle early: the
			// game marks the confirm button, and says why in the marker's tooltip.
			if (view.earlyEndMarker != null)
				b.Line(view.earlyEndMarker, () => GameData.Text("WorldUI_EmbarkScreen_EarlyEndMarker_Tooltip_Desc"));
			b.Button(pick.confirmButton).WithRefusal(() => EmbarkRefusal(pick));
			b.Button(view.cancelButton);
		}

		// Why the game's confirm button refuses (BuildingsPickScreen.ShouldConfirmBeInteractable).
		private static string EmbarkRefusal(BuildingsPickScreen pick) {
			if (MB.TutorialService.IsActive()) return null;
			if (!pick.IsCaravanPicked()) return Loc.T("worldmap.embark.no_caravan");
			int left = pick.CalculateTotalPointsLeft();
			if (left >= 0) return null;
			return Localization.Plurals.Text("worldmap.embark.over_budget", -left, new { count = -left });
		}
	}
}
