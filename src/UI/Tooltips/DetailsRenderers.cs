using ATSAccessibility.UI.Tooltips.Renderers;

namespace ATSAccessibility.UI.Tooltips {
	/// <summary>Every details renderer, asked in order: the first that handles a thing writes
	/// it. Put a renderer for a more specific type before the one for its base type.</summary>
	public static class DetailsRenderers {
		private static readonly DetailsRenderer[] All = {
			new PlainTextRenderer(),
			new PlainDetailsRenderer(),
			new LiveTextRenderer(),
			new GoodRenderer(),
			new HostilityRenderer(),
			new NewcomersRenderer(),
			new VillagerRenderer(),
			// Glade events derive from the building types: these stay before the building renderers.
			new RelicModelRenderer(),
			new RelicRenderer(),
			new NaturalResourceRenderer(),
			new ResourceNodeRenderer(),
			new OreRenderer(),
			new SpringRenderer(),
			new GrassFieldRenderer(),
			new GladeRenderer(),
			new OrderRenderer(),
			new OrderObjectiveRenderer(),
			new TraderRenderer(),
			new TradeTownRenderer(),
			new RouteRenderer(),
			new StorageOperationRenderer(),
			new HookRenderer(),
			new EffectRenderer(),
			new BuildingPerkRenderer(),
			new VillagerPerkRenderer(),
			new WorldFieldRenderer(),
			new CycleEffectRenderer(),
			new WorldModifierRenderer(),
			new AscensionModifierRenderer(),
			new SeasonalEffectRenderer(),
			new MetaRewardRenderer(),
			new CapitalUpgradeRenderer(),
			new GoalRenderer(),
			new DifficultyRenderer(),
			new BuildingRenderer(),
			new RecipeRenderer(),
			new GoodsSetRenderer(),
			new SpeciesRenderer(),
			new NeedRenderer(),
			new ResolveEffectRenderer(),
		};

		/// <summary>The renderer for a thing, or null when it is null, destroyed or of a kind
		/// that has none.</summary>
		public static DetailsRenderer For(object thing) {
			if (!Details.Present(thing)) return null;
			foreach (var renderer in All)
				if (renderer.Handles(thing)) return renderer;
			return null;
		}
	}
}
