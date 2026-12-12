using System;
using ATSAccessibility.Screens.Buildings;
using ATSAccessibility.Screens.Economy;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Buildings;
using Eremite.Buildings.UI;
using Eremite.Model;
using Eremite.View.HUD;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.BuildingsCivic {
	/// <summary>
	/// The hearth's panel: the fire, the fuels it may burn, sacrifices, the hearth's level, and on
	/// tabs of their own the corruption and the services of the Commons. The firekeeper is in the
	/// shared workers section. The panel has no upgrades part: a hearth's levels are not bought.
	/// </summary>
	internal static class HearthLayout {
		private const string Fire = "fire";
		private const string Fuels = "fuels";
		private const string Sacrifices = "sacrifices";
		private const string Hub = "hub";
		private const string Blight = "blight";
		private const string Services = "services";

		public static void Register() {
			// The sections after the fire are named by the headers the game shows on them, where
			// the header is where the framework looks for it; otherwise by a string of the mod's.
			BuildingSections.For<HearthPanel>((sections, panel) => {
				sections.Remove(BuildingSections.Upgrades);
				sections.Add(Fire, BuildingSections.Order.Workers + 50, null, b => FireState(b, panel));
				sections.Add(BuildingSections.Tabs, BuildingSections.Order.Tabs, "buildings.section.tabs", b => CommonSections.Tabs(b, panel.tabsPanel));
				sections.Add(Fuels, BuildingSections.Order.Recipes, "buildingscivic.hearth.section.fuels", b => AllowedFuels(b, panel.fuelsPanel), panel.fuelsPanel);
				sections.Add(Sacrifices, BuildingSections.Order.Recipes + 50, "buildingscivic.hearth.section.sacrifices", b => Sacrifice(b, panel), SacrificePart(panel));
				sections.Add(Hub, BuildingSections.Order.Ingredients, "buildingscivic.hearth.section.hub", b => Level(b, panel.hubPanel), panel.hubPanel);
				sections.Add(Blight, BuildingSections.Order.Storage, "buildingscivic.hearth.section.blight", b => Corruption(b, panel.hearthBlightPanel), panel.hearthBlightPanel);
				sections.Add(Services, BuildingSections.Order.Storage + 50, "buildingscivic.hearth.section.services", b => Commons(b, panel.servicesPanel), panel.servicesPanel);
			});
		}

		// ---- the fire ----

		// The bar of the fire, which is on every tab, and the fuel thrown in last. The time runs
		// down all the time, so it is read on arrival only; the fire getting low or going out is
		// spoken under the focus.
		private static void FireState(GraphBuilder b, HearthPanel panel) {
			var fire = panel.firePanel;
			if (!GraphBuilderControls.Shown(fire) || fire.hearth == null) return;
			b.Line(fire, "fire", () => fire.hearth.IsFireOn()
					? Loc.T("buildingscivic.hearth.fire", new {
						percent = Mathf.RoundToInt(fire.hearth.state.burningTimeLeft / fire.hearth.model.maxBurningTime * 100f),
						time = GameData.MinSec(fire.hearth.state.burningTimeLeft / GameMB.EffectsService.GetFuelRate()),
					})
					: Loc.T("buildingscivic.hearth.fire.none"))
				.WithValue(() => !fire.hearth.IsFireOn() ? Loc.T("buildingscivic.hearth.fire.out")
					: fire.hearth.IsFireLow() ? Loc.T("buildingscivic.hearth.fire.low") : null)
				.WithDetails(Help(panel.fuelsPanel));
			var fuel = fire.fuelSlot;
			if (GraphBuilderControls.Shown(fuel))
				b.Line(fuel, "fuel", () => Loc.T("buildingscivic.hearth.burning", new { good = Spoken.GoodName(fuel.good) }))
					.WithThing(() => fuel.good);
		}

		// ---- fuels ----

		// The frame a fuel's priority was changed: the line then says the priority, not on or off.
		private static int _priorityFrame = -1;

		// One line per fuel: Enter allows or forbids it, Left and Right step its priority (0 to 3).
		// A priority change deals the slots out again at once, so what is said after it is read by
		// the good and not from the slot.
		private static void AllowedFuels(GraphBuilder b, HearthFuelsPanel fuels) {
			if (!GraphBuilderControls.Shown(fuels)) return;
			foreach (var each in fuels.slots) {
				if (!GraphBuilderControls.Shown(each) || each.model == null) continue;
				var slot = each;
				GoodModel good = slot.model;
				var node = ControlNodes.Toggle(slot.toggleButton, () => GameMB.HearthService.CanBeBurned(good.Name), () => good.displayName.Text);
				var prio = slot.prioPanel;
				// The first tutorial hides the priorities.
				if (GraphBuilderControls.Shown(prio)) {
					Func<int> priority = () => GameMB.HearthService.GetPriority(good.Name);
					Func<string> said = () => Loc.T("common.pick.priority", new { number = GameData.Signed(priority()) });
					node.WithValue(() => priority() > 0 ? said() : null, live: false);
					var allowed = node.StateText;
					node.StateText = () => _priorityFrame == Time.frameCount ? said() : allowed();
					node.OnAdjust = (sign, large) => {
						if (Press.Left(sign > 0 ? prio.plusButton : prio.minusButton)) _priorityFrame = Time.frameCount;
						else ControlNodes.Refuse();
					};
					node.AlsoRole(ControlTypes.Slider);
				}
				node.WithValue(() => Loc.T("buildingscivic.hearth.burns", new { time = slot.timeText.text }), live: false)
					.WithDetails(Details.Of(good));
				b.AddItem(BuildingNodes.Id(fuels, "fuel:" + good.Name), node);
			}
		}

		// ---- sacrifices ----

		// The box around the sacrifices has no class of its own; the storm switch sits in a row of it.
		private static Component SacrificePart(HearthPanel panel)
			=> panel.stopAfterStormToggle != null ? panel.stopAfterStormToggle.transform.parent.parent : null;

		// One line per good that can be sacrificed: Left and Right step its level through the
		// game's own buttons. Then the switch that stops them all when the storm ends, or the
		// game's text saying why nothing can be sacrificed.
		private static void Sacrifice(GraphBuilder b, HearthPanel panel) {
			var part = SacrificePart(panel);
			if (!GraphBuilderControls.Shown(part)) return;
			foreach (var each in panel.effectsButtons) {
				if (!GraphBuilderControls.Shown(each) || each.recipeState == null) continue;
				var slot = each;
				var hearth = slot.hearth;
				var state = slot.recipeState;
				var recipe = slot.recipeModel;
				var node = ControlNodes.Stepper(() => recipe.goodPerMin.good.displayName.Text, () => QuickBuilding.SacrificeLevel(hearth, state, recipe),
						slot.picker.negativeButton, slot.picker.positiveButton)
					.WithValue(() => hearth.HaveGoodsFor(state) ? null : Loc.T("buildings.cost.lacking"))
					.With(GraphNodes.TooltipPart(slot.GetRecipeDesc))
					.WithDetails((Action)(() => Details.OpenPage(doc => doc
						.Heading(recipe.displayName.Text)
						.Text(slot.GetRecipeDesc())
						.Link(recipe.goodPerMin.good)
						.Link(recipe.effect))));
				// The game greys the raise while the warehouse lacks the good. Lowering is refused
				// only at 0, which stays silent: the reason is for a raise alone.
				int sign = 0;
				var adjust = node.OnAdjust;
				node.OnAdjust = (step, large) => { sign = step; adjust(step, large); };
				node.WithRefusal(() => sign > 0 && !hearth.HaveGoodsFor(state) ? EconomyParts.NotEnough(recipe.goodPerMin.good.displayName.Text) : null);
				b.AddItem(BuildingNodes.Id(state, "sacrifice"), node);
			}
			b.Text(panel.noEffectsTexts).WithDetails(Help(part));
			b.Toggle(panel.stopAfterStormToggle).WithDetails(Help(part));
		}

		// ---- the hearth's level ----

		// The level reached; every level there is, as the panel's row of effect icons shows them;
		// then what the next one needs.
		private static void Level(GraphBuilder b, HearthHubPanel hub) {
			if (!GraphBuilderControls.Shown(hub) || hub.hearth == null) return;
			b.Text(hub.currentText).WithDetails(Help(hub));
			var tiers = MB.Settings.hubsTiers;
			for (int i = 0; i < tiers.Length; i++) {
				int at = i;
				var tier = tiers[i];
				// The level is named after its effect.
				b.Line(tier, "tier", () => tier.displayName.Text)
					.WithValue(() => TierState(hub.hearth, at))
					.WithThing(() => tier.effect);
			}
			b.Text(hub.requirmentsText);
			b.Text(hub.nextLockedText);
			Requirements(b, hub, hub.GetNextOrLast(), "next:");
		}

		private static string TierState(Hearth hearth, int index) {
			if (hearth.state.hubIndex >= index) return Loc.T("buildingscivic.hearth.level.reached");
			return MB.MetaPerksService.GetUnlockedHubs() > index
				? Loc.T("buildingscivic.hearth.level.ahead")
				: Loc.T("buildingscivic.hearth.level.locked");
		}

		// What a level needs, counted by the panel itself and named as the panel's slots name it.
		// Read from the level and not from those slots: the panel only has slots for the next level.
		private static void Requirements(GraphBuilder b, HearthHubPanel hub, HubTier tier, string part) {
			var config = hub.Config;
			if (tier.minPopulation > 0)
				Requirement(b, tier, part + "population", () => config.populationName.Text, hub.CountPopulationFor, tier.minPopulation,
					() => GameData.Text(config.populationDesc.key, tier.minPopulation));
			if (tier.minInstitutions > 0)
				Requirement(b, tier, part + "institutions", () => config.institutionsName.Text, hub.CountInstitutionsFor, tier.minInstitutions,
					() => GameData.Text(config.institutionsDesc.key, tier.minInstitutions));
			foreach (var each in tier.decorations) {
				var need = each;
				if (need.amount <= 0) continue;
				Requirement(b, tier, part + need.tier.Name,
					() => GameData.Text(config.decorationsName.key, need.tier.displayName.Text),
					() => hub.CountDecorationsFor(need.tier), need.amount,
					() => GameData.Text(config.decorationsDesc.key, need.tier.displayName.Text, need.amount));
			}
		}

		private static void Requirement(GraphBuilder b, HubTier tier, string part, Func<string> name, Func<int> have, int need, Func<string> description) {
			// Not b.Line, which reads its text on every render: the count walks the settlement's buildings.
			Func<string> text = () => BuildingNodes.Fact(name(), Loc.T("common.amount.of", new { amount = have(), max = need }));
			var node = GraphNodes.Text(text).WithText(name, description);
			node.SearchText = name;
			b.AddItem(BuildingNodes.Id(tier, part), node);
		}

		// ---- corruption ----

		// The corruption of the main hearth, what the cysts add to it, the alert, and what happens
		// when it is full.
		private static void Corruption(GraphBuilder b, HearthBlightPanel blight) {
			if (!GraphBuilderControls.Shown(blight) || blight.hearth == null) return;
			b.Line(blight, "corruption", () => BuildingNodes.Fact(GameData.Text("GameUI_HearthPanel_Blight_Tooltip_Header"), blight.barCounter.text))
				.WithDetails(Help(blight));
			// The game's "2x (cyst) = +120 / minute = 19% max.": the last figure is where the bar ends
			// up by the end of this storm, or of the next one outside a storm (HearthBlightPanel.SetUpText).
			b.Line(blight.text, "summary", () => Loc.T("buildingscivic.hearth.cysts", new {
				count = Eremite.GameMB.BlightService.GetGlobalActiveCysts(),
				cysts = GameData.Text("GameUI_CystSlotTooltip_Header"),
				rate = Eremite.GameMB.BlightService.GetGlobalCorruptionPerMin().RoundToInt(),
				percent = Eremite.MB.TextsService.GetPercentage(Eremite.GameMB.BlightService.GetPredictedPercentageCorruption().RoundToPerc()),
			}));
			var alert = blight.corruptionAlertTrigger;
			if (GraphBuilderControls.Shown(alert))
				b.Line(alert, "alert", blight.GetAlertTooltipName).WithControlDetails(alert);
			var effect = blight.effect;
			if (GraphBuilderControls.Shown(effect) && effect.model != null)
				b.Line(effect, "effect", () => Loc.T("buildingscivic.hearth.corrupted", new { effect = effect.model.DisplayName }))
					.WithThing(() => effect.model);
		}

		// ---- services ----

		// The Commons: the button that sets them up while they are locked, otherwise one line per
		// service. The game's checkbox on a service does not switch it: it opens the consumption
		// window, so it is a button of its own under the service.
		private static void Commons(GraphBuilder b, HearthServicesPanel services) {
			if (!GraphBuilderControls.Shown(services) || services.hearth == null) return;
			if (services.lockedContent.activeSelf) {
				foreach (var text in services.lockedContent.GetComponentsInChildren<TMP_Text>(false))
					if (!text.transform.IsChildOf(services.button.transform)) b.Text(text).WithDetails(Help(services));
				var unlock = b.Button(services.button, () => services.buttonText.text)
					.WithValue(() => services.CanUnlock() ? null : Loc.T("buildings.cost.lacking"))
					.WithControlDetails(services.unlockButtonTooltipTrigger);
				// Unlocking swaps the whole content: land on the first service, not outside the section.
				unlock.OnActivate = () => {
					if (!Press.Left(services.button)) { ControlNodes.Refuse(); return; }
					if (!services.lockedContent.activeSelf) Navigation.FocusStop(BuildingSections.StopKey(Services));
				};
				// The game greys the button while the warehouse lacks the price it shows.
				unlock.WithRefusal(() => EconomyParts.NotEnough(services.hearth.model.extraRecipesUnlockPrice.ToGood()));
				return;
			}
			foreach (var each in services.recipesSlots) {
				if (!GraphBuilderControls.Shown(each) || each.model == null) continue;
				var slot = each;
				var head = GraphNodes.Group(() => slot.nameText.text)
					.WithValue(() => Spoken.Good(slot.goodSlot.good), live: false)
					.WithValue(() => slot.model.grade != null && slot.model.grade.isVisible ? Icons.Stars(slot.model.grade.level) : null, live: false)
					.WithValue(() => Loc.T(slot.GetToggleStatus() ? "common.value.on" : "common.value.off"))
					.WithThing(() => slot.model);
				b.BeginGroup(BuildingNodes.Id(slot.model, "service"), head);
				b.Button(slot.toggleButton, () => GameData.Text("MetaReward_ConsumptionControlActivation_Name"))
					.WithControlDetails(slot.toggleTrigger);
				b.Button(slot.needSlot.button, () => Loc.T("buildings.recipe.all"))
					.WithThing(() => slot.model.servedNeed);
				b.EndGroup();
			}
			// No line here stands for the part as a whole, so its explanation is a line of its own.
			var help = HelpTrigger(services);
			if (help != null) b.Line(services, "help", () => help.GetDesc());
		}

		// ---- the game's explanation of a part ----

		// Every part of the panel explains itself in a tooltip on its header bar. The prefab keeps
		// the trigger as an object named "TooltipTrigger" with no field pointing at it. It is read
		// at rest, so that it works for a part on another tab.
		private static SimpleTooltipTrigger HelpTrigger(Component part) {
			if (part == null) return null;
			foreach (var trigger in part.GetComponentsInChildren<SimpleTooltipTrigger>(true))
				if (trigger.name == "TooltipTrigger") return trigger;
			return null;
		}

		private static Action Help(Component part) => Details.OfText(
			() => { var help = HelpTrigger(part); return help != null && !string.IsNullOrEmpty(help.headerKey) ? GameData.Text(help.headerKey) : null; },
			() => { var help = HelpTrigger(part); return help != null && !string.IsNullOrEmpty(help.descKey) ? help.GetDesc() : null; });
	}
}
