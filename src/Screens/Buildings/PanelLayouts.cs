using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite.Buildings;
using Eremite.Buildings.UI;
using Eremite.View;
using Eremite.View.UI;

namespace ATSAccessibility.Screens.Buildings {
	/// <summary>
	/// The layouts of the production panels and of the plain ones: for each of the game's panel
	/// classes, the sections it adds to what its base classes declare (see
	/// <see cref="BuildingSections"/>). <c>SimplePanel</c> (roads, farm fields, and the trading
	/// post, altar and others while they are being built) adds nothing and so has no entry.
	/// </summary>
	internal static class PanelLayouts {
		private const string Mode = "mode";
		private const string Fields = "fields";
		private const string Water = "water";
		private const string Fuel = "fuel";
		private const string ActiveEffects = "active";
		private const string FuelRods = "rods";

		public static void Register() {
			BuildingSections.For<WorkshopPanel>((sections, panel) => {
				sections.Add(BuildingSections.Recipes, BuildingSections.Order.Recipes, "buildings.section.recipes", b => RecipeSections.Recipes(b, panel.recipesButtons), RecipeSections.PanelOf(panel.recipesButtons));
				sections.Add(BuildingSections.Ingredients, BuildingSections.Order.Ingredients, "buildings.section.ingredients",
					b => ProductionSections.IngredientsStorage(b, panel.ingredientsPanel, panel.ingredientsPanel.slots), panel.ingredientsPanel);
				sections.Add(BuildingSections.Storage, BuildingSections.Order.Storage, "buildings.section.storage", b => ProductionSections.Storage(b, panel.storagePanel), panel.storagePanel);
				sections.Add(BuildingSections.Rainpunk, BuildingSections.Order.Rainpunk, "buildings.section.rainpunk",
					b => ProductionSections.Rainpunk(b, panel.rainpunkPanel), panel.rainpunkPanel);
				sections.Add(FuelRods, BuildingSections.Order.Rainpunk + 50, "buildings.section.rods",
					b => ProductionSections.FuelRods(b, panel.fuelRodsPanel), panel.fuelRodsPanel);
			});

			BuildingSections.For<BlightPostPanel>((sections, panel) => {
				sections.Add(BuildingSections.Recipes, BuildingSections.Order.Recipes, "buildings.section.recipes", b => RecipeSections.Recipes(b, panel.recipesButtons), RecipeSections.PanelOf(panel.recipesButtons));
				sections.Add(BuildingSections.Ingredients, BuildingSections.Order.Ingredients, "buildings.section.ingredients",
					b => ProductionSections.IngredientsStorage(b, panel.ingredientsPanel, panel.ingredientsPanel.slots), panel.ingredientsPanel);
				sections.Add(Fuel, BuildingSections.Order.Storage, "buildings.section.fuel", b => ProductionSections.BlightFuel(b, panel.fuelPanel), panel.fuelPanel);
			});

			BuildingSections.For<CampPanel>((sections, panel) => {
				sections.Add(Mode, BuildingSections.Order.Recipes, "buildings.section.mode", b => CampModes(b, panel), Parent(panel.noneButton));
				sections.Add(BuildingSections.Storage, BuildingSections.Order.Storage, "buildings.section.storage", b => ProductionSections.Storage(b, panel.storagePanel), panel.storagePanel);
			});

			BuildingSections.For<FarmPanel>((sections, panel) => {
				sections.Add(BuildingSections.Recipes, BuildingSections.Order.Recipes, "buildings.section.recipes", b => RecipeSections.Recipes(b, panel.recipesButtons), RecipeSections.PanelOf(panel.recipesButtons));
				sections.Add(Fields, BuildingSections.Order.Recipes + 50, "buildings.section.fields", b => FarmFields(b, panel), Parent(panel.fieldsText));
				sections.Add(BuildingSections.Storage, BuildingSections.Order.Storage, "buildings.section.storage", b => ProductionSections.Storage(b, panel.storagePanel), panel.storagePanel);
			});

			BuildingSections.For<GathererHutPanel>((sections, panel) => {
				sections.Add(BuildingSections.Recipes, BuildingSections.Order.Recipes, "buildings.section.recipes", b => RecipeSections.Recipes(b, panel.recipesButtons), RecipeSections.PanelOf(panel.recipesButtons));
				sections.Add(BuildingSections.Storage, BuildingSections.Order.Storage, "buildings.section.storage", b => ProductionSections.Storage(b, panel.storagePanel), panel.storagePanel);
			});

			BuildingSections.For<CollectorPanel>((sections, panel) => {
				sections.Add(BuildingSections.Recipes, BuildingSections.Order.Recipes, "buildings.section.recipes", b => RecipeSections.Recipes(b, panel.recipesButtons), RecipeSections.PanelOf(panel.recipesButtons));
				sections.Add(BuildingSections.Storage, BuildingSections.Order.Storage, "buildings.section.storage", b => ProductionSections.Storage(b, panel.storagePanel), panel.storagePanel);
			});

			BuildingSections.For<MinePanel>((sections, panel) => {
				sections.Add(BuildingSections.Recipes, BuildingSections.Order.Recipes, "buildings.section.recipes", b => RecipeSections.Recipes(b, panel.recipesButtons), RecipeSections.PanelOf(panel.recipesButtons));
				sections.Add(BuildingSections.Storage, BuildingSections.Order.Storage, "buildings.section.storage", b => ProductionSections.Storage(b, panel.storagePanel), panel.storagePanel);
			});

			BuildingSections.For<ExtractorPanel>((sections, panel) =>
				sections.Add(Water, BuildingSections.Order.Recipes, "buildings.section.water",
					b => ProductionSections.Water(b, () => panel.current != null ? panel.current.GetWaterType() : null,
						panel.waterCounter, panel.timeCounter, panel.tankBar, panel.waterTrigger), Parent(panel.tankBar)));

			BuildingSections.For<RainCatcherPanel>((sections, panel) =>
				sections.Add(Water, BuildingSections.Order.Recipes, "buildings.section.water",
					b => ProductionSections.Water(b, () => panel.current != null ? panel.current.GetCurrentWaterType() : null,
						panel.waterCounter, panel.timeCounter, panel.tankBar, panel.waterTrigger), Parent(panel.tankBar)));

			// A decoration: the effects it has while it stands.
			BuildingSections.For<DecorationPanel>((sections, panel) =>
				sections.Add(ActiveEffects, BuildingSections.Order.Effects - 50, "buildings.section.active_effects", b => {
					if (panel.activeEffectsParent == null || !panel.activeEffectsParent.activeInHierarchy) return;
					foreach (var slot in panel.activeEffects) CommonSections.Effect(b, slot);
				}, panel.activeEffectsParent != null ? panel.activeEffectsParent.transform : null));
		}

		private static UnityEngine.Component Parent(UnityEngine.Component part) => part != null ? part.transform.parent : null;

		// A woodcutters' camp: which trees it may cut. One of the five is picked. With Shift held
		// (or Backspace) the game sets the mode on every camp.
		private static void CampModes(GraphBuilder b, CampPanel panel) {
			// In the order the panel lists them.
			CampMode(b, panel.noneButton);
			CampMode(b, panel.noGlades);
			CampMode(b, panel.onlyMarkedGlades);
			CampMode(b, panel.onlyMarked);
			CampMode(b, panel.noGladesAndOnlyMarked);
		}

		private static void CampMode(GraphBuilder b, ToggleButton mode) {
			if (mode == null) return;
			b.Choice(mode.button, () => mode.IsOn(), () => ControlLabels.Of(mode) ?? Details.NameOfControl(mode.button))
				.WithModifiedClick(mode.button, ClickModifier.More);
		}

		// A farm: how many fields in reach are sown and plowed, and the button that starts
		// placing a new field.
		private static void FarmFields(GraphBuilder b, FarmPanel panel) {
			b.Text(panel.fieldsText);
			b.Text(panel.plowedFieldsText).WithDetails(Details.OfControl(panel.plowedFieldsTooltipTrigger));
			var field = panel.slot;
			if (field != null)
				b.Button(field.button, () => Loc.T("buildings.farm.build", new { building = field.nameText.text }))
					.WithDetails(Details.Of(() => field.model));
		}
	}
}
