using Eremite;
using Eremite.Model.Configs;
using Eremite.Model.State;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>The settlement's hostility, which the game has no model object for: pass
	/// <see cref="Now"/> where a thing is expected.</summary>
	public sealed class HostilityDetails {
		public static readonly HostilityDetails Now = new HostilityDetails();
		private HostilityDetails() { }
	}

	/// <summary>
	/// Hostility of the forest, as the game's HostilityTooltip shows it: the level, the points
	/// towards the next level, the difficulty multiplier, each source with its count and the
	/// points it gives, and the resolve effect the level brings. The tooltip labels the points
	/// with a bar and a source's points with their place in a column; here each has words.
	/// </summary>
	public sealed class HostilityRenderer: DetailsRenderer<HostilityDetails> {
		protected override string Name(HostilityDetails hostility) =>
			GameData.InSettlement ? GameData.Text("GameUI_HostilityHUD_Hostility", GameMB.StateService.Hostility.level) : null;

		protected override void Render(HostilityDetails hostility, DetailsDoc doc) {
			if (!GameData.InSettlement) return;
			HostilityState state = GameMB.StateService.Hostility;
			BiomeHostilityConfig config = GameMB.Biome.hostility;
			var service = GameMB.HostilityService;

			doc.Line(Loc.T("tooltips.hostility.points", new { points = state.points, next = service.GetPointsForNextLevel() }));
			doc.Line(GameData.Text("GameUI_HostilityHUD_MultiplierHeader", service.GetMultiplier()));

			foreach (var source in config.sources) {
				if (!state.sources.TryGetValue(source.source, out HostilitySourceState from)) continue;
				string label = GameData.Text(config.GetLabelFor(source.source).key,
					from.sourceAmount, service.GetPointsForEachSource(source.source), config.GetAmountFor(source.source));
				doc.Fact(label, MB.RichTextService.GetFormatedCounter(from.points, forceNoPlus: true));
			}

			if (config.resolveEffect != null) {
				doc.Line(GameData.Text(config.resolveEffectFormatedName.key, state.level), config.resolveEffect);
				doc.Line(GameData.Text(config.resolveEffectFormatedDescription.key,
					GameMB.EffectsService.GetResolveFor(config.resolveEffect) * state.level));
			}
			doc.Line(GameData.Text("GameUI_HostilityHUD_TooltipFootnote"));
		}
	}
}
