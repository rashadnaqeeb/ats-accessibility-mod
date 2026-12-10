using System.Collections.Generic;
using ATSAccessibility.Screens.Economy;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite.Buildings;
using Eremite.Buildings.UI;
using Eremite.Characters;
using Eremite.Characters.Automatons;
using Eremite.Characters.Villagers;
using Eremite.View.HUD;
using Eremite.View.HUD.Orders;
using Eremite.View.HUD.Perks;
using Eremite.View.UI;
using UnityEngine;

namespace ATSAccessibility.Screens.Buildings {
	/// <summary>
	/// The sections every building panel has, built from the parts the game's <c>BuildingPanel</c>
	/// and <c>ProductionBuildingPanel</c> base classes hold: the status lines with the header
	/// buttons, the construction site, the workers, the tabs, the upgrades, the effects and the
	/// statistics. Each method declares one section from the live part it is given and declares
	/// nothing while the game is not showing that part.
	/// </summary>
	public static class CommonSections {
		internal static void Register() {
			BuildingSections.For<BuildingPanel>((sections, panel) => {
				sections.Add(BuildingSections.Status, BuildingSections.Order.Status, null, b => Status(b, panel));
				sections.Add(BuildingSections.Construction, BuildingSections.Order.Construction, "buildings.section.construction", b => Construction(b, panel.constructionPanel), panel.constructionPanel);
				sections.Add(BuildingSections.Workers, BuildingSections.Order.Workers, "buildings.section.workers", b => Workers(b, panel.workersPanel));
				sections.Add(BuildingSections.Upgrades, BuildingSections.Order.Upgrades, "buildings.section.upgrades", b => Upgrades(b, panel.upgradesPanel),
					hintPart: panel.upgradesPanel != null ? panel.upgradesPanel.transform.Find("Levels") : null);
				sections.Add(BuildingSections.Effects, BuildingSections.Order.Effects, "buildings.section.effects", b => Effects(b, panel.effectsPanel), panel.effectsPanel);
			});
			BuildingSections.For<ProductionBuildingPanel>((sections, panel) => {
				sections.Add(BuildingSections.Tabs, BuildingSections.Order.Tabs, "buildings.section.tabs", b => Tabs(b, panel.tabsPanel));
				sections.Add(BuildingSections.Statistics, BuildingSections.Order.Statistics, "buildings.section.statistics", b => Statistics(b, panel.statsPanel), panel.statsPanel);
			});
		}

		// ---- status ----

		private static string Hush() {
			Tts.Stop();
			return null;
		}

		/// <summary>The building's name with its state: "Lumber Mill, paused". The first line of the
		/// panel and what is spoken when the panel turns to another building.</summary>
		public static string Heading(BuildingPanel panel) {
			string state = State(panel);
			return string.IsNullOrEmpty(state) ? panel.nameText.text : panel.nameText.text + ", " + state;
		}

		private static string State(BuildingPanel panel) {
			var building = BuildingPanel.currentBuilding;
			if (building == null) return null;
			var parts = new List<string>();
			if (!building.BuildingState.finished) parts.Add(Loc.T("buildings.status.construction"));
			if (building.IsSleeping.Value) parts.Add(Loc.T("buildings.status.paused"));
			// "(2/3)": which of the buildings of this kind, where the panel can step through them.
			if (GraphBuilderControls.Shown(panel.amountText)) parts.Add(panel.amountText.text.Trim('(', ')', ' '));
			return string.Join(", ", parts);
		}

		/// <summary>The top of the panel: name and state, the label, the description, the
		/// specializations, then the header buttons: pause, move, previous and next building.</summary>
		public static void Status(GraphBuilder b, BuildingPanel panel) {
			b.Line(panel.nameText, "heading", () => Heading(panel))
				.WithThing(() => BuildingPanel.currentBuilding);
			// Some buildings carry their own name as the label too.
			if (panel.label != null && panel.label.text != panel.nameText.text) b.Text(panel.label);
			b.Text(panel.descText);
			// The game writes the specializations as icons only: the line names them.
			if (GraphBuilderControls.Shown(panel.specializationText))
				b.Line(panel.specializationText, "specializations", Specializations)
					.WithControlDetails(panel.specializationTextTrigger).NoDescription();

			var sleep = panel.sleepButton;
			if (sleep != null)
				b.Button(sleep.button, () => Loc.T(BuildingPanel.currentBuilding != null && BuildingPanel.currentBuilding.IsSleeping.Value
						? "buildings.status.activate" : "buildings.status.deactivate")).WithControlDetails(sleep.trigger)
					.WithResult(() => SleepState(BuildingPanel.currentBuilding));
			var move = panel.moveButton;
			if (move != null)
				b.Button(move.button).WithControlDetails(move.trigger).WithMoveRefusal(move);
			// The panel turns to another building: its first line answers the key.
			b.Button(panel.prevButton, () => Loc.T("buildings.status.previous")).WithResult(Hush);
			b.Button(panel.nextButton, () => Loc.T("buildings.status.next")).WithResult(Hush);
		}

		// "Specialization bonus: Farming (Proficiency)", for the tags the panel shows as icons now. Null for none.
		private static string Specializations() {
			var building = BuildingPanel.currentBuilding;
			if (building == null || building.BuildingModel.tags == null) return null;
			var names = new List<string>();
			foreach (var tag in building.BuildingModel.tags)
				if (tag != null && tag.ShouldBeShown() && building.IsTagActive(tag)) names.Add(tag.longTooltip.Text.Replace('\n', ' '));
			string list = Spoken.Join(names);
			return list == null ? null : GameData.Text("GameUI_BuildingPanel_SpecializationHeader") + " " + list;
		}

		/// <summary>"Cookhouse inactive": what came of switching a building on or off.</summary>
		public static string SleepState(Building building) => building == null ? null
			: Loc.T(building.IsSleeping.Value ? "maptools.sleep.paused" : "maptools.sleep.resumed", new { name = building.DisplayName });

		// ---- construction ----

		/// <summary>A building that is not finished: progress, the materials delivered out of
		/// those needed, and the construction priority.</summary>
		public static void Construction(GraphBuilder b, BuildingConstructionPanel site) {
			if (!GraphBuilderControls.Shown(site)) return;
			b.Line(site.progressText, "progress", () => BuildingNodes.Fact(Loc.T("buildings.construction.progress"), site.progressText.text));
			foreach (var slot in site.ingredientsSlots) Material(b, slot);
			Priority(b, site.priorityPanel);
		}

		/// <summary>A good with "delivered of needed", as the construction site shows its materials.</summary>
		public static void Material(GraphBuilder b, RangeGoodSlot slot) {
			if (!GraphBuilderControls.Shown(slot)) return;
			b.Line(slot, "material", () => BuildingNodes.Fact(Spoken.GoodName(slot.good), slot.counter.text))
				.WithThing(() => slot.good);
		}

		/// <summary>One of the game's priority panels (construction, deposits, lakes): a number
		/// from -5 to 5. On a construction site Shift applies it to every site, as Shift and click
		/// does there.</summary>
		public static void Priority(GraphBuilder b, BasePriorityPanel priority) {
			if (!GraphBuilderControls.Shown(priority)) return;
			b.Stepper(() => Loc.T("buildings.priority"), () => GameData.Signed(priority.input.text), priority.minusButton, priority.plusButton);
		}

		// ---- workers ----

		/// <summary>The worker slots. Enter opens the game's ring of species (and, on a taken slot,
		/// "remove"); Backspace is the right click, which takes the worker out. With Shift held
		/// either does it for every slot of the building.</summary>
		public static void Workers(GraphBuilder b, BuildingWorkersPanel workers) {
			if (!GraphBuilderControls.Shown(workers)) return;
			foreach (var slot in workers.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var worker = slot;
				// The name is the live part: a slot that fills or empties under the focus says who
				// is in it now. The task and the good change all the time and are read on arrival only.
				var node = b.Button(worker.button, () => WorkerName(worker.actor));
				node.Announcements = new List<NodeAnnouncement> {
					new NodeAnnouncement(() => WorkerName(worker.actor), live: true, kind: AnnouncementKinds.Label),
					GraphNodes.ValuePart(() => WorkerDoing(worker.actor), live: false),
					GraphNodes.ValuePart(() => WorkerGood(worker), live: false),
					GraphNodes.DisabledPart(() => Press.Usable(worker.button)),
				};
				// The game answers a click on a worker bound to the building (an automaton), and a
				// right click on an empty slot, only with its failed sound: say why.
				node.OnActivate = () => {
					bool bound = worker.actor != null && worker.actor.IsBoundToWorkplace;
					if (!Press.Left(worker.button)) ControlNodes.Refuse();
					else if (bound) ControlNodes.Refuse(() => Loc.T("buildings.worker.bound"));
				};
				node.OnSecondary = () => {
					bool none = worker.actor == null;
					bool bound = !none && worker.actor.IsBoundToWorkplace;
					if (!Press.Right(worker.button)) ControlNodes.Refuse();
					else if (none || bound) ControlNodes.Refuse(() => Loc.T(none ? "maptools.destroy.nothing" : "buildings.worker.bound"));
				};
				if (worker.actor is Villager) node.WithThing(() => worker.actor);
				else node.WithControlDetails(worker);
			}
		}

		private static string WorkerName(Actor actor) {
			if (actor == null) return Loc.T("buildings.worker.empty");
			if (actor is Villager villager) return VillagerName(villager);
			if (actor is Automaton automaton && automaton.model != null) return automaton.model.displayName.Text;
			return null;
		}

		/// <summary>A villager's name and species.</summary>
		public static string VillagerName(Villager villager)
			=> Spoken.Join(Details.NameOf(villager), villager.raceModel != null ? villager.raceModel.displayName.Text : null);

		private static string WorkerDoing(Actor actor) => actor != null ? actor.GetTaskDescription() : null;

		// The good the slot shows beside a worker: what the worker is making or carrying.
		private static string WorkerGood(BuildingWorkerSlot slot) {
			var status = slot.statusSlot;
			if (slot.actor == null || status == null || !GraphBuilderControls.Shown(status.goodSlot)) return null;
			return Spoken.Good(status.goodSlot.good);
		}

		// ---- tabs ----

		/// <summary>The panel's tabs. The game shows the parts of one tab at a time, so the
		/// sections after this one are those of the picked tab.</summary>
		public static void Tabs(GraphBuilder b, AnimatedTabsPanel tabs) {
			if (!GraphBuilderControls.Shown(tabs)) return;
			foreach (var tab in tabs.tabs) b.Tab(tab, tabs);
		}

		// ---- upgrades ----

		/// <summary>The upgrade levels, each with its perks to choose from, then the cost of the
		/// picked perk and the Upgrade button. Enter on a perk picks it, which shows its cost.</summary>
		public static void Upgrades(GraphBuilder b, BuildingUpgradesPanel upgrades) {
			if (!GraphBuilderControls.Shown(upgrades)) return;
			foreach (var level in upgrades.levels) {
				if (!GraphBuilderControls.Shown(level)) continue;
				var slot = level;
				b.PushContext(Loc.T("buildings.upgrade.level", new { level = slot.header.text }), null, positions: false);
				foreach (var perk in slot.slots) UpgradePerk(b, slot, perk);
				b.PopContext();
			}

			b.Text(upgrades.header);
			if (upgrades.noGoodsText != null && upgrades.noGoodsText.activeInHierarchy)
				foreach (var text in upgrades.noGoodsText.GetComponentsInChildren<TMPro.TMP_Text>(false)) b.Text(text);
			for (int i = 0; i < upgrades.goods.Count; i++) UpgradeCost(b, upgrades, i);
			b.Button(upgrades.upgradeButton).WithResult(upgrades.upgradeButton, () => Loc.T("buildings.upgrade.done"))
				.WithRefusal(() => UpgradeRefusal(upgrades));
		}

		// Why the game greys the Upgrade button: no perk picked, or the warehouse lacks a good of
		// its cost. (Only the next level's perks can be picked, and none of them is owned yet.)
		private static string UpgradeRefusal(BuildingUpgradesPanel upgrades) {
			if (upgrades.currentPerkSlot == null) return Loc.T("buildings.upgrade.pick");
			var lacking = new List<string>();
			for (int i = 0; i < upgrades.currentLevelSlot.Model.requiredGoods.Length; i++)
				if (!upgrades.HasEnoughGoodsFor(i)) lacking.Add(Spoken.GoodName(upgrades.GetGoodPickedAt(i)));
			return lacking.Count == 0 ? null : EconomyParts.NotEnough(Spoken.Join(lacking));
		}

		private static void UpgradePerk(GraphBuilder b, BuildingLevelSlot level, UpgradePerkSlot perk) {
			if (!GraphBuilderControls.Shown(perk)) return;
			b.Choice(perk.button, () => level.current == perk, () => perk.model.DisplayName)
				.WithValue(() => perk.completedMarker.activeSelf ? Loc.T("buildings.upgrade.owned") : perk.model.GetAmountText())
				.WithThing<object>(() => new BuildingPerkDetails(perk.model, perk.building))
				.WithRefusal(() => level.Level > perk.building.GetCurrentLevel() + 1 ? Loc.T("buildings.upgrade.previous_first")
					: level.Level <= perk.building.GetCurrentLevel() ? Loc.T("buildings.upgrade.already") : null);
		}

		// One good of the picked perk's cost. Where the game offers alternatives the slot is a
		// button that opens its ring of goods; otherwise it is only a line.
		private static void UpgradeCost(GraphBuilder b, BuildingUpgradesPanel upgrades, int index) {
			var slot = upgrades.goods[index];
			if (!GraphBuilderControls.Shown(slot)) return;
			System.Func<string> label = () => Spoken.Good(slot.current);
			System.Func<string> lacking = () => upgrades.currentPerkSlot != null && !upgrades.HasEnoughGoodsFor(index)
				? Loc.T("buildings.cost.lacking") : null;
			// One identity either way: the game switches the slot's button on and off as the
			// picked perk changes.
			var node = slot.button.enabled ? ControlNodes.Button(slot.button, label) : GraphNodes.Text(label);
			b.AddItem(BuildingNodes.Id(slot, "cost"), node.WithValue(lacking)
				.WithValue(() => slot.button.enabled && slot.set != null ? Spoken.Alternatives(slot.set.goods.Length - 1) : null, live: false)
				.WithThing(() => slot.current));
		}

		// ---- effects ----

		/// <summary>The effects in force on this building, as the panel's Effects tab lists them.</summary>
		public static void Effects(GraphBuilder b, BuildingEffectsPanel effects) {
			if (!GraphBuilderControls.Shown(effects)) return;
			foreach (var slot in effects.slots) Perk(b, slot);
		}

		/// <summary>One effect with its stacks; Space opens its page with the live numbers.</summary>
		public static void Perk(GraphBuilder b, PerkSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.model == null) return;
			b.Line(slot, "perk", () => slot.state != null && slot.state.stacks > 1
					? Localization.Plurals.Text("buildings.effect.stacks", slot.state.stacks, new { name = slot.model.DisplayName, stacks = slot.state.stacks })
					: slot.model.DisplayName)
				.WithThing<object>(() => new PerkDetails(slot.model, slot.state));
		}

		/// <summary>One effect shown by a plain effect slot (a decoration's, a fuel rod's): its
		/// name and the amount the slot shows. Where the game gives the slot a button (an effect
		/// that can be previewed on the map), Enter presses it.</summary>
		public static void Effect(GraphBuilder b, EffectSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.model == null) return;
			System.Func<string> name = () => slot.model.DisplayName;
			var node = GraphBuilderControls.Shown(slot.interactionButton) ? ControlNodes.Button(slot.interactionButton, name) : GraphNodes.Text(name);
			node.SearchText = name;
			b.AddItem(BuildingNodes.Id(slot, "effect"), node
				.WithValue(() => slot.amountText != null && slot.amountText.textMesh != null ? slot.amountText.textMesh.text : null)
				.WithThing(() => slot.model));
		}

		// ---- objectives ----

		/// <summary>One objective of an order (a glade event's, a seal part's), with the game's
		/// warning when it shows one. It goes by the objective's state: the game fills the same
		/// slots again for the next order.</summary>
		public static void Objective(GraphBuilder b, ObjectiveSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.logic == null) return;
			b.Line(slot.state, "objective", () => OrderObjectiveRenderer.Summary(new OrderObjective(slot.logic, slot.state)))
				.WithValue(() => GraphBuilderControls.Shown(slot.warningMarker) ? slot.logic.GetWarningText() : null)
				.WithThing<object>(() => new OrderObjective(slot.logic, slot.state));
		}

		// ---- statistics ----

		/// <summary>The production statistics: per worker, the speed and the chances the game lists.</summary>
		public static void Statistics(GraphBuilder b, ProductionBuildingStatsPanel stats) {
			if (!GraphBuilderControls.Shown(stats)) return;
			// Headers and values are siblings in the order the game shows them.
			Transform list = null;
			if (stats.cateogires.Count > 0 && stats.cateogires[0] != null) list = stats.cateogires[0].transform.parent;
			else if (stats.slots.Count > 0 && stats.slots[0] != null) list = stats.slots[0].transform.parent;
			if (list == null) return;
			foreach (Transform child in list) {
				if (!child.gameObject.activeInHierarchy) continue;
				var category = child.GetComponent<LabelCategory>();
				if (category != null) {
					b.Text(category.text);
					continue;
				}
				var value = child.GetComponent<LabelValueSlot>();
				if (value != null)
					b.Line(value, "stat", () => BuildingNodes.Fact(value.label.text, value.value.text)).WithControlDetails(value);
			}
		}
	}
}
