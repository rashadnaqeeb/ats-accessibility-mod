using System;
using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.Screens.Buildings;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Buildings.UI;
using Eremite.Buildings.UI.Poros;
using Eremite.Buildings.UI.Shrines;
using Eremite.Characters.Villagers;
using Eremite.Model;
using Eremite.View.HUD;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.BuildingsService {
	/// <summary>
	/// The layouts of the hydrant, house, shrine, service building, poro and fishing hut panels:
	/// what each adds to the sections every building has (see <see cref="BuildingSections"/>).
	/// The warehouse is in <see cref="StorageLayout"/>.
	/// </summary>
	internal static class ServiceLayouts {
		public static void Register() {
			BuildingSections.For<HydrantPanel>((sections, panel) =>
				sections.Add("fuel", BuildingSections.Order.Storage, "buildings.section.fuel",
					b => ProductionSections.BlightFuel(b, panel.fuelPanel), panel.fuelPanel));

			BuildingSections.For<HousePanel>((sections, panel) => {
				sections.Add(BuildingSections.Tabs, BuildingSections.Order.Tabs, "buildings.section.tabs", b => CommonSections.Tabs(b, panel.tabsPanel));
				sections.Add("residents", BuildingSections.Order.Recipes, null, b => Residents(b, panel));
			});

			BuildingSections.For<ShrinePanel>((sections, panel) =>
				sections.Add("abilities", BuildingSections.Order.Recipes, null, b => Abilities(b, panel)));

			BuildingSections.For<InstitutionPanel>((sections, panel) => {
				sections.Add(BuildingSections.Tabs, BuildingSections.Order.Tabs, "buildings.section.tabs", b => CommonSections.Tabs(b, panel.tabsPanel));
				sections.Add("services", BuildingSections.Order.Recipes, "buildingsservice.section.services",
					b => { foreach (var slot in panel.recipesSlots) Service(b, slot); }, BuildingNodes.PanelOf(panel.recipesSlots));
				sections.Add("passive", BuildingSections.Order.Recipes + 50, "buildings.section.active_effects",
					b => { foreach (var slot in panel.activeEffectsSlots) WorkerEffect(b, slot); }, BuildingNodes.PanelOf(panel.activeEffectsSlots));
				sections.Add(BuildingSections.Ingredients, BuildingSections.Order.Ingredients, "buildings.section.ingredients",
					b => ProductionSections.IngredientsStorage(b, panel.storagePanel, panel.storagePanel.slots), panel.storagePanel);
			});

			BuildingSections.For<PoroPanel>((sections, panel) => {
				sections.Add("happiness", BuildingSections.Order.Recipes + 20, "buildingsservice.section.happiness", b => Happiness(b, panel.happinessPanel), panel.happinessPanel);
				sections.Add("needs", BuildingSections.Order.Recipes, "buildingsservice.section.needs",
					b => { foreach (var slot in panel.needsSlots) PoroNeed(b, slot); }, BuildingNodes.PanelOf(panel.needsSlots));
				sections.Add("product", BuildingSections.Order.Storage, "buildings.section.storage", b => PoroProduct(b, panel.productPanel), panel.productPanel);
			});

			BuildingSections.For<FishingHutPanel>((sections, panel) => {
				sections.Add(BuildingSections.Recipes, BuildingSections.Order.Recipes, "buildings.section.recipes",
					b => RecipeSections.Recipes(b, panel.recipesButtons), BuildingNodes.PanelOf(panel.recipesButtons));
				sections.Add("bait", BuildingSections.Order.Recipes + 40, "buildingsservice.section.bait", b => Bait(b, panel.baitPanel), panel.baitPanel);
				if (GameData.Has("Eremite.Buildings.UI.NearbyLakesPanel")) AddLakes(sections, panel);
			});
		}

		// Not in the demo's older game (GameData.Has).
		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
		private static void AddLakes(SectionList sections, FishingHutPanel panel)
			=> sections.Add("lakes", BuildingSections.Order.Recipes + 20, null, b => Lakes(b, panel.nearbyLakesPanel), hintPart: panel.nearbyLakesPanel);

		/// <summary>What the game explains about a part of a panel when the mouse is over its
		/// background. The prefabs keep it as a child with no field pointing at it, so it is found
		/// by name. Null when the part has none.</summary>
		internal static Action Help(Component part) {
			var trigger = part != null ? part.transform.Find("BG/TooltipTrigger") : null;
			return trigger != null ? Details.OfControl(trigger) : null;
		}

		/// <summary>A part's header as a line of its own, with the part's explanation on Space, for
		/// a section whose other lines all have details of their own.</summary>
		internal static void Header(GraphBuilder b, Component part, string path) {
			var header = part.transform.Find(path);
			if (header != null) b.Text(header.GetComponent<TMP_Text>()).WithDetails(Help(part));
		}

		private static string Percent(float value) => MB.TextsService.GetPercentage(value);

		// ---- house ----

		// The game's count of them, "Residents 2/2", with its explanation of the places' button on
		// Space (on a resident Space is the resident's page). Then one line per place: who lives there, or empty, or locked. Enter is the round button,
		// which locks or unlocks one place of the house, always the last (a resident without a
		// place moves out), so the answer ends with the game's own count. Beside a resident with work is
		// the button that goes to the workplace.
		private static void Residents(GraphBuilder b, HousePanel panel) {
			var first = panel.slots.FirstOrDefault(GraphBuilderControls.Shown);
			if (first == null) return;
			b.Text(panel.residentsText).WithControlDetails(first.mainButtonTrigger);
			foreach (var place in panel.slots) {
				if (!GraphBuilderControls.Shown(place)) continue;
				var slot = place;
				b.StartRow();
				var node = b.Button(slot.mainButton, () => Resident(slot)).WithLiveName()
					.WithResult(() => Spoken.Join(Resident(slot), panel.residentsText.text));
				if (slot.villager != null) node.WithThing(() => slot.villager);
				else node.WithControlDetails(slot.mainButtonTrigger);
				b.Button(slot.workplaceButton, () => BuildingNodes.Fact(Loc.T("buildingsservice.house.workplace"), Workplace(slot.villager)?.displayName.Text))
					.WithThing(() => Workplace(slot.villager));
				b.EndRow();
			}
		}

		private static string Resident(HouseResidentButton slot) {
			if (slot.isLocked) return Loc.T("buildingsservice.house.locked");
			return slot.villager != null ? CommonSections.VillagerName(slot.villager) : Loc.T("buildingsservice.house.empty");
		}

		private static Eremite.Buildings.BuildingModel Workplace(Villager villager)
			=> villager != null && villager.HasWorkplace() ? villager.GetWorkplace().BuildingModel : null;

		// ---- shrine ----

		// The tiers, each with its effects. An effect is a button the game makes the player hold.
		private static void Abilities(GraphBuilder b, ShrinePanel panel) {
			b.Text(panel.header).WithControlDetails(panel.tooltipTrigger);
			foreach (var slot in panel.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var tier = slot;
				b.PushContext(tier.model.label.Text, null, positions: false);
				foreach (var effect in tier.slots)
					// The game draws a blend over a used-up tier, which takes the clicks.
					HoldEffect(b, effect.button, effect.slot, () => tier.CanBeUsed(),
						() => tier.model.charges > 0 ? GameData.Text("GameUI_ShrinePanel_ChargesLeft", tier.state.chargesLeft)
							// No limit: the state counts the uses all the same.
							: tier.state.chargesLeft < tier.model.charges ? Loc.T("buildingsservice.shrine.used", new { count = tier.model.charges - tier.state.chargesLeft }) : null,
						() => tier.model.charges > 0 && tier.state.chargesLeft <= 0);
				b.PopContext();
			}
		}

		/// <summary>An effect the player uses by holding its button down, with the charges left.
		/// The charges are live: they are what says the effect was used. <paramref name="spent"/>:
		/// no charges are left, which is then the answer to Enter.</summary>
		internal static void HoldEffect(GraphBuilder b, ChargedButton button, EffectSlot effect, Func<bool> usable, Func<string> charges, Func<bool> spent) {
			if (!GraphBuilderControls.Shown(button) || effect.model == null) return;
			Func<string> name = () => Spoken.Effect(effect.model);
			var node = b.HoldButton(button, name).WithThing(() => effect.model);
			var hold = node.OnActivate;
			node.OnActivate = () => {
				if (usable()) hold();
				else ControlNodes.Refuse();
			};
			node.Announcements = new List<NodeAnnouncement> {
				GraphNodes.LabelPart(name),
				// A court's choices share one name and differ in the picture of a species.
				GraphNodes.ValuePart(() => Spoken.Join(EffectLinks.Concerns(effect.model).OfType<RaceModel>().Select(race => race.pluralName.Text)), live: false),
				GraphNodes.ValuePart(charges),
				GraphNodes.DisabledPart(() => usable() && Press.Usable(button)),
				GraphNodes.TooltipPart(() => EffectFacts.Does(effect.model)),
			};
			node.WithRefusal(() => spent() ? Loc.T("buildingsservice.charges.none") : null);
		}

		// ---- service building ----

		// One service: the need it serves and whether it is allowed. The game's toggle does not
		// switch it but opens the consumption control window, when the player has that. Under it:
		// the good it uses, who wants it, and the button to the recipes window.
		private static void Service(GraphBuilder b, InstitutionRecipeSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.state == null) return;
			object recipe = slot.state;
			var head = ControlNodes.Toggle(slot.toggleButton, () => slot.toggleCheckmark.activeSelf, () => slot.nameText.text);
			head.StateText = null;
			head.OnActivate = () => {
				// A press the game refuses is still sent: it answers with its failed sound.
				bool open = slot.IsConsumptionControlActive();
				if (!Press.Left(slot.toggleButton) || !open) ControlNodes.Refuse();
			};
			head.WithThing(() => slot.model).WithRefusal(() => MB.MetaPerksService.IsConsumptionControlEnabled()
				? GameData.Text("GameUI_ConsumptionPopupButton_Blocked", GameMB.EffectsService.GetEffectsDisplayList(GameMB.StateService.Effects.consumptionControlLocks))
				: GameData.Text("GameUI_ConsumptionPopupButton_LockedInMeta_Desc"));
			// The switch's tooltip only names the window it opens.
			head.NoDescription();
			b.BeginGroup(BuildingNodes.Id(recipe, "service"), head);

			if (slot.model.isGoodConsumed) Good(b, BuildingNodes.Id(recipe, "good"), slot.setSlot,
				() => Loc.T("buildings.recipe.ingredient", new { goods = Spoken.Good(slot.setSlot.current) }));
			else b.Line(recipe, "free", () => Loc.T("buildingsservice.service.free"));

			b.Line(recipe, "species", () => Loc.T("buildingsservice.service.species", new { species = SpeciesWith(slot.model.servedNeed) }))
				.WithThing(() => slot.model.servedNeed);
			RecipeSections.AllRecipes(b, recipe, slot.needSlot.button);
			b.EndGroup();
		}

		// The species of this settlement that have a need. The game hides the ones yet to arrive.
		private static string SpeciesWith(NeedModel need) {
			var names = new List<string>();
			foreach (var race in GameMB.RacesService.ReaveledRaces)
				if (race.HasNeed(need)) names.Add(race.pluralName.Text);
			return names.Count == 0 ? Loc.T("buildingsservice.service.no_species") : string.Join(", ", names);
		}

		// A requirement that takes one of several goods: a button that opens the game's ring of
		// goods, or a line where there is only one.
		private static NodeVtable Good(GraphBuilder b, ControlId id, GoodsSetSlot slot, Func<string> label) {
			var node = slot.button.enabled ? ControlNodes.Button(slot.button, label) : GraphNodes.Text(label);
			node.WithThing(() => slot.current);
			b.AddItem(id, node);
			return node;
		}

		// An effect the building gives while enough workers are in it.
		private static void WorkerEffect(GraphBuilder b, InstitutionEffectSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.model == null) return;
			b.Line(slot, "effect", () => Spoken.Effect(slot.model.effect))
				.WithValue(() => Loc.T("buildingsservice.effect.workers", new { workers = slot.model.minWorkers }), live: false)
				.WithValue(() => Loc.T(slot.institution != null && slot.institution.CountWorkers() >= slot.model.minWorkers
					? "buildingsservice.effect.active" : "buildingsservice.effect.inactive"))
				.WithThing(() => slot.model.effect);
		}

		// ---- poro ----

		// Levels move all the time and are read on arrival, from the state the bars follow (the
		// bars themselves slide to it).
		private static void Happiness(GraphBuilder b, PoroHappinessPanel panel) {
			if (!GraphBuilderControls.Shown(panel) || panel.poro == null) return;
			b.Line(panel, "level", () => Percent(panel.poro.state.happiness)).WithDetails(Help(BuildingNodes.Parent(panel)));
			foreach (var effect in panel.slots) {
				if (!GraphBuilderControls.Shown(effect)) continue;
				var slot = effect;
				b.Line(slot, "effect", () => Spoken.Effect(slot.effect.effect))
					.WithValue(() => Loc.T("buildingsservice.poro.effect", new { percent = Percent(slot.effect.minHappines) }), live: false)
					.WithValue(() => slot.poro.IsEffectActive(slot.effect) ? Loc.T("buildingsservice.effect.active") : null)
					.WithThing(() => slot.effect.effect);
			}
		}

		// A need is one row: the feeding button with the level, the price and what it brings the
		// level to, and beside it the good, where there is a choice.
		private static void PoroNeed(GraphBuilder b, PoroNeedSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.state == null) return;
			Func<string> level = () => Percent(slot.state.level);
			Func<string> goods = () => Spoken.Good(slot.good.current);
			Func<string> lacking = () => slot.poro.HasEnoughGoodsFor(slot.state, slot.model) ? null : Loc.T("buildings.cost.lacking");
			b.StartRow();
			b.Button(slot.button, () => slot.nameText.text)
				.WithResult(level)
				.WithValue(level, live: false)
				.WithValue(() => Loc.T("buildingsservice.poro.feed", new { goods = goods(), percent = Percent(Mathf.Clamp01(slot.state.level + slot.model.needPerServing)) }), live: false)
				.WithValue(lacking)
				.WithThing(() => slot.good.current)
				// The game takes no feeding while the need is full.
				.WithRefusal(() => slot.state.level >= 1f ? Loc.T("buildingsservice.poro.full") : lacking());
			if (slot.good.button.enabled)
				Good(b, ControlNodes.Id(slot.good), slot.good, () => Loc.T("buildingsservice.poro.change")).WithValue(goods);
			b.EndRow();
		}

		private static void PoroProduct(GraphBuilder b, PoroProductPanel panel) {
			if (!GraphBuilderControls.Shown(panel)) return;
			CommonSections.Material(b, panel.good);
			b.Line(panel, "progress", () => BuildingNodes.Fact(Loc.T("buildings.construction.progress"), panel.barCounter.text)).WithDetails(Help(panel));
			b.Button(panel.button).WithResult(() => BuildingNodes.Fact(Spoken.GoodName(panel.good.good), panel.good.counter.text))
				.WithRefusal(() => panel.poro.CanGatherProducts() ? null : Loc.T("common.press.nothing_to_collect"));
		}

		// ---- fishing hut ----

		private static void Bait(GraphBuilder b, BaitPanel bait) {
			if (!GraphBuilderControls.Shown(bait)) return;
			b.Dropdown(bait.dropdown.dropdown, () => Loc.T("buildingsservice.bait.mode"));
			CommonSections.Material(b, bait.baitSlot.goodSlot);
			// Enter opens the recipes window on the ingredient.
			var ingredient = bait.ingredientSlot;
			b.Button(ingredient.goodSlot.button, () => Loc.T("buildings.recipe.ingredient", new { goods = Spoken.Good(ingredient.good) }))
				.WithValue(() => ingredient.missingHighlight.gameObject.activeSelf ? Loc.T("buildings.cost.lacking") : null)
				.WithThing(() => ingredient.good);
			b.Line(bait.productSlot, () => Loc.T("buildings.recipe.output", new { goods = Spoken.Good(bait.productSlot) }))
				.WithDetails(Help(bait));
		}

		// The lakes in reach. Enter moves the camera to one and opens its panel.
		private static void Lakes(GraphBuilder b, NearbyLakesPanel panel) {
			if (!GraphBuilderControls.Shown(panel)) return;
			Header(b, panel, "Header");
			bool any = false;
			foreach (var shown in panel.slots) {
				if (!GraphBuilderControls.Shown(shown) || shown.lake == null) continue;
				any = true;
				var slot = shown;
				b.AddItem(BuildingNodes.Id(slot.lake, "lake"),
					ControlNodes.Button(slot.button, () => MB.Settings.GetGood(slot.lake.GetProducedGood()).displayName.Text)
						.WithValue(() => slot.counter.text, live: false)
						.WithThing(() => slot.lake));
			}
			if (!any) b.Line(panel, "none", () => Loc.T("buildingsservice.ponds.none"));
		}
	}
}
