using System;
using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Characters.Villagers;
using Eremite.Model;
using Eremite.Model.Effects;
using Eremite.Model.Meta;
using Eremite.Model.State;
using Eremite.WorldMap;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>An effect together with the live perk state the settlement holds for it, as a
	/// perk slot has both. The stacks are read from the state when the page is written.</summary>
	public sealed class PerkDetails {
		public readonly EffectModel Effect;
		public readonly PerkState State;

		public PerkDetails(EffectModel effect, PerkState state) {
			Effect = effect;
			State = state;
		}
	}

	/// <summary>A building perk together with the building it is on, for the perks whose
	/// description depends on the building. The building may be null.</summary>
	public sealed class BuildingPerkDetails {
		public readonly BuildingPerkModel Perk;
		public readonly Building Building;

		public BuildingPerkDetails(BuildingPerkModel perk, Building building = null) {
			Perk = perk;
			Building = building;
		}
	}

	/// <summary>
	/// An effect: a perk, a cornerstone, an order reward, anything that is an
	/// <see cref="EffectModel"/>. Also a <see cref="PerkDetails"/> or the settlement's own
	/// <see cref="PerkState"/>, which add the stacks. What the game's EffectTooltip and PerkTooltip
	/// show, then links to the things the effect concerns.
	/// </summary>
	public sealed class EffectRenderer: DetailsRenderer {
		public override bool Handles(object thing) => thing is EffectModel || thing is PerkDetails || thing is PerkState;

		private static EffectModel Model(object thing, out int stacks) {
			stacks = 1;
			switch (thing) {
				case EffectModel model:
					return model;
				case PerkDetails perk:
					if (perk.State != null) stacks = perk.State.stacks;
					return perk.Effect;
				case PerkState state:
					stacks = state.stacks;
					return GameData.Effect(state.name);
				default:
					return null;
			}
		}

		public override string Name(object thing) => Model(thing, out _)?.DisplayName;

		public override string Does(object thing) => EffectFacts.Does(Model(thing, out _));

		public override string Title(object thing) {
			var model = Model(thing, out int stacks);
			if (model == null) return null;
			return EffectFacts.WithStacks(model.DisplayName, stacks);
		}

		public override void Render(object thing, DetailsDoc doc) {
			var model = Model(thing, out _);
			if (model == null) return;
			EffectFacts.Write(model, doc);
			// In a settlement the game shows such a reward's building in the effect's place.
			if (!GameData.InSettlement) return;
			var building = model is BuildingEffectModel gives && gives.showBlueprintTooltip ? gives.building
				: model is ReplaceBuildingEffectModel replaces && replaces.showBlueprintTooltip ? replaces.building : null;
			if (building == null) return;
			doc.Heading(building.displayName.Text);
			DetailsRenderers.For(building)?.Render(building, doc);
		}
	}

	/// <summary>The lines of an effect, shared by everything that is an effect underneath: a
	/// world map modifier, a difficulty modifier, a forest mystery.</summary>
	internal static class EffectFacts {
		/// <summary>The effect's description and everything after it.</summary>
		/// <param name="withLabel">False leaves out the effect's own label, for a caller that
		/// has written a better one.</param>
		/// <param name="afterDescription">Writes the caller's own lines straight after the
		/// description, where the game's tooltip has them.</param>
		public static void Write(EffectModel model, DetailsDoc doc, bool withLabel = true, Action<DetailsDoc> afterDescription = null) {
			string description = Try(() => model.Description);
			doc.Text(description);
			afterDescription?.Invoke(doc);
			doc.Line(Kind(model, withLabel));
			if (model.isEthereal && OnOffer(model)) doc.Text(GameData.Text("GameUI_CornerstonesPopup_EtherealTooltip_Desc"));
			// The good an effect gives or takes, as the tooltip's counter shows it.
			if (GameData.InSettlement && model.HasStoredAmount)
				doc.Fact(Loc.T("tooltips.stored"), Try(() => model.GetStoredAmount.ToString()));
			doc.Text(Try(model.GetTooltipFootnote));
			State(model, doc);
			Links(model, description, doc);
		}

		// Whether the effect is one of the cornerstones to choose from now.
		private static bool OnOffer(EffectModel model) {
			if (!GameData.InSettlement) return false;
			var pick = GameMB.CornerstonesService.GetCurrentPick();
			return pick != null && pick.options != null && pick.options.Contains(model.Name);
		}

		/// <summary>"positive" or "negative" for an effect whose frame the game colours by it. Null for
		/// one whose frame shows its rarity instead.</summary>
		public static string Polarity(EffectModel model) {
			bool byPolarity = model.frameColorByPositive;
			if (!byPolarity && model.rarity == EffectRarity.None) {
				var color = model.GetColor();
				byPolarity = color == GameData.Settings.RewardColorCommonPositive || color == GameData.Settings.RewardColorCommonNegative;
			}
			return byPolarity ? Polarity(model.IsPositive) : null;
		}

		/// <summary>"positive" or "negative", which the game shows as a colour.</summary>
		public static string Polarity(bool positive) => Screens.Meta.MetaParts.Polarity(positive);

		/// <summary>"Name x3", as the perk tooltip writes stacks; the bare name for one.</summary>
		public static string WithStacks(string name, int stacks) =>
			stacks > 1 ? Localization.Plurals.Text("tooltips.effect.stacks", stacks, new { name, stacks }) : name;

		/// <summary>What an effect does, on one line, for a list that names it. Null where its short
		/// name says it all (<see cref="OrderRenderer.RewardLine"/>): goods, villagers, reputation, a
		/// building.</summary>
		public static string Does(EffectModel model) {
			switch (model) {
				case null:
				case GoodsEffectModel _:
				case NewVillagersEffectModel _:
				case NewRandomVillagersEffectModel _:
				case ReputationEffectModel _:
				case BuildingEffectModel _:
				case ReplaceBuildingEffectModel _:
					return null;
			}
			string text = OneLine(Try(() => model.Description));
			return GameData.IsMissing(text) ? null : text;
		}

		/// <summary>A text's paragraphs as one line.</summary>
		public static string OneLine(string raw) => TextUtil.StripRichText(string.Join(" ", TextUtil.Paragraphs(raw)));

		/// <summary>A text's first sentence, without its full stop.</summary>
		public static string Sentence(string raw) {
			string text = OneLine(raw);
			if (string.IsNullOrEmpty(text)) return null;
			int end = text.IndexOf(". ", StringComparison.Ordinal);
			int wide = text.IndexOf('\u3002');
			if (wide >= 0 && (end < 0 || wide < end)) end = wide;
			return (end < 0 ? text : text.Substring(0, end)).TrimEnd('.', '\u3002', ' ');
		}

		/// <summary>Reads a text of the game's that may fail. Some effects ask the settlement's
		/// services for the numbers in their texts and throw outside one: that line is then left
		/// out and the rest of the page still stands.</summary>
		public static string Try(Func<string> read) {
			try {
				return read();
			} catch (Exception) {
				return null;
			}
		}

		// "Cornerstone, Epic, Ethereal": the label under the name, the rarity the frame colour
		// stands for, the ethereal marker of a reward pick.
		private static string Kind(EffectModel model, bool withLabel) {
			var parts = new List<string>();
			if (withLabel && model.label != null) parts.Add(model.label.displayName.Text);
			if (model.rarity != EffectRarity.None) parts.Add(model.rarity.Localize());
			if (model.isEthereal) parts.Add(Loc.T("tooltips.effect.ethereal"));
			parts.Add(Polarity(model));
			parts.RemoveAll(string.IsNullOrWhiteSpace);
			return string.Join(", ", parts);
		}

		// What the perk tooltip's two state panels show for a hooked effect that is running in
		// this settlement: its progress, then the progress towards its removal.
		private static void State(EffectModel model, DetailsDoc doc) {
			if (!GameData.InSettlement) return;
			try {
				var source = model is CompositeEffectModel composite && composite.hasNestedStatePreview
					? composite.GetNestedEffectForStatePreview()
					: model;
				if (!(source is HookedEffectModel hooked)) return;
				var active = GameMB.StateService.HookedEffects.activeEffects;
				if (hooked.hasDynamicStatePreview)
					foreach (var state in active)
						if (!state.isRemovalHook && state.model == hooked.Name)
							doc.Line(hooked.GetDynamicStatePreview(state));
				if (hooked.hasRemovalDynamicStatePreview)
					foreach (var state in active)
						if (state.isRemovalHook && state.model == hooked.Name)
							doc.Line(hooked.GetRemovalDynamicStatePreview(state));
			} catch (Exception e) {
				Main.Log?.Error("[details] state preview of " + model.Name + " threw: " + e.Message);
			}
		}

		// The things the effect concerns, on one line, then the named effects inside it.
		private static void Links(EffectModel model, string description, DetailsDoc doc) {
			var things = EffectLinks.Concerns(model);
			// Goods named by icons in the description are linked from that line already.
			foreach (object named in TextLinks.In(description)) things.Remove(named);
			Concerns(things, doc);

			string own = TextUtil.StripRichText(Try(() => model.DisplayName));
			var said = new List<string>();
			foreach (var nested in EffectLinks.Nested(model)) {
				string name = TextUtil.StripRichText(Try(() => nested.DisplayName));
				// Most nested effects are parts of the description above and carry the parent's
				// name or none.
				if (GameData.IsMissing(name) || name == own || said.Contains(name)) continue;
				said.Add(name);
				doc.Fact(Loc.T("tooltips.effect.includes"), OrderRenderer.FullLine(nested), nested);
			}
		}

		/// <summary>"Concerns: A, B", each a link. Nothing when there is nothing to name.</summary>
		public static void Concerns(List<object> things, DetailsDoc doc) =>
			doc.List(Loc.T("tooltips.effect.concerns"), things);
	}

	/// <summary>A building perk (an upgrade, a rainpunk engine level), from a
	/// <see cref="BuildingPerkModel"/> or a <see cref="BuildingPerkDetails"/> that names its
	/// building. What the game's slots show for one: name and description.</summary>
	public sealed class BuildingPerkRenderer: DetailsRenderer {
		public override bool Handles(object thing) => thing is BuildingPerkModel || thing is BuildingPerkDetails;

		private static BuildingPerkModel Model(object thing, out Building building) {
			building = null;
			if (thing is BuildingPerkDetails details) {
				// A building that was destroyed while the page was open.
				if (details.Building != null) building = details.Building;
				return details.Perk;
			}
			return thing as BuildingPerkModel;
		}

		public override string Name(object thing) => Model(thing, out _)?.DisplayName;

		public override string Does(object thing) {
			var model = Model(thing, out var building);
			return model == null ? null : EffectFacts.OneLine(EffectFacts.Try(() => model.GetDescription(building)));
		}

		public override void Render(object thing, DetailsDoc doc) {
			var model = Model(thing, out var building);
			if (model == null) return;
			doc.Text(EffectFacts.Try(() => model.GetDescription(building)));
			doc.Text(EffectFacts.Try(model.GetTooltipFootnote));
			EffectFacts.Concerns(EffectLinks.Concerns(model), doc);
		}
	}

	/// <summary>A villager perk: name and description, as the villager panel's slots show it.</summary>
	public sealed class VillagerPerkRenderer: DetailsRenderer<VillagerPerkModel> {
		protected override string Name(VillagerPerkModel model) => model.displayName.Text;

		public override string Does(object thing) => EffectFacts.OneLine(EffectFacts.Try(() => ((VillagerPerkModel)thing).Description));

		protected override void Render(VillagerPerkModel model, DetailsDoc doc) {
			doc.Text(EffectFacts.Try(() => model.Description));
		}
	}

	/// <summary>A world map cycle effect (a cycle perk, an embark bonus, an ability), from a
	/// <see cref="CycleEffectModel"/> or the cycle's own <see cref="CyclePerkState"/>, which adds
	/// the stacks and the games left. What the game's CyclePerkTooltip shows.</summary>
	public sealed class CycleEffectRenderer: DetailsRenderer {
		public override bool Handles(object thing) => thing is CycleEffectModel || thing is CyclePerkState || thing is CycleAbilityState;

		private static CycleEffectModel Model(object thing, out CyclePerkState state) {
			state = thing as CyclePerkState;
			string name = state != null ? state.model : (thing as CycleAbilityState)?.model;
			if (name == null) return thing as CycleEffectModel;
			var settings = GameData.Settings;
			return settings != null && settings.ContainsCycleEffect(name) ? settings.GetCycleEffect(name) : null;
		}

		public override string Name(object thing) => Model(thing, out _)?.DisplayName;

		public override string Does(object thing) {
			var model = Model(thing, out _);
			return model == null ? null : EffectFacts.OneLine(EffectFacts.Try(() => model.Description));
		}

		public override string Title(object thing) {
			var model = Model(thing, out var state);
			if (model == null) return null;
			return EffectFacts.WithStacks(model.DisplayName, state != null ? state.stacks : 1);
		}

		public override void Render(object thing, DetailsDoc doc) {
			var model = Model(thing, out var state);
			if (model == null) return;
			doc.Text(EffectFacts.Try(() => model.Description));
			if (model.label != null) doc.Line(model.label.displayName.Text);
			doc.Line(EffectFacts.Polarity(model.IsPositive));
			if (thing is CycleAbilityState ability) doc.Line(GameData.Text("WorldUI_CyclePerksHUD_ChargesLeft", ability.charges));
			if (state != null && model.HasDuration)
				doc.Line(GameData.Text("WorldUI_CyclePerksHUD_GamesLeftSufix", state.wonGamesLeft));
			EffectFacts.Concerns(EffectLinks.Concerns(model), doc);
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	using System.Text;
	using ATSAccessibility.UI.Tooltips.Renderers;

	public static partial class DetailsDev {
		/// <summary>The effect with this model name, or the first whose model name or display
		/// name contains the text, ignoring case.</summary>
		public static EffectModel Effect(string name) =>
			FindEffectKind(GameData.Settings.effects, name, effect => effect.DisplayName);

		/// <summary>The first effect of the class with this name ("RecipeEffectModel"), or of a
		/// class whose name contains the text: one of each family without knowing a model's name.
		/// <paramref name="skip"/> passes over that many matches.</summary>
		public static EffectModel EffectOfType(string typeName, int skip = 0) {
			foreach (bool exact in new[] { true, false })
				foreach (var effect in GameData.Settings.effects) {
					if (effect == null) continue;
					string type = effect.GetType().Name;
					if (exact ? type != typeName : !EffectKindContains(type, typeName)) continue;
					if (skip-- <= 0) return effect;
				}
			return null;
		}

		/// <summary>A perk the settlement owns, with its live state: by model name or display
		/// name. With no name, the first that has more than one stack.</summary>
		public static PerkDetails Perk(string name = null) {
			if (!GameData.InSettlement) return null;
			foreach (var state in GameMB.StateService.Effects.perks.Values) {
				var model = GameMB.GameModelService.GetEffect(state.name);
				if (model == null) continue;
				bool match = string.IsNullOrEmpty(name)
					? state.stacks > 1
					: EffectKindContains(state.name, name) || EffectKindContains(TextUtil.StripRichText(model.DisplayName), name);
				if (match) return new PerkDetails(model, state);
			}
			return null;
		}

		/// <summary>The perks the settlement owns: model name, stacks and display name, one a
		/// line, to pick names for <see cref="Perk"/>.</summary>
		public static string Perks() {
			if (!GameData.InSettlement) return "(not in a settlement)";
			var text = new StringBuilder();
			foreach (var state in GameMB.StateService.Effects.perks.Values)
				text.Append(state.name).Append(" x").Append(state.stacks).Append(state.hidden ? " hidden" : "")
					.Append("  ").Append(TextUtil.StripRichText(GameMB.GameModelService.GetEffect(state.name)?.DisplayName)).Append('\n');
			return text.ToString();
		}

		/// <summary>The effects running hooks in this settlement, one model name a line: the
		/// ones whose page has a live state preview.</summary>
		public static string HookedEffects() {
			if (!GameData.InSettlement) return "(not in a settlement)";
			var text = new StringBuilder();
			foreach (var state in GameMB.StateService.HookedEffects.activeEffects)
				text.Append(state.model).Append(state.isRemovalHook ? " (removal)" : "").Append('\n');
			return text.ToString();
		}

		public static BuildingPerkModel BuildingPerk(string name) =>
			FindEffectKind(GameData.Settings.buildingsPerks, name, perk => perk.DisplayName);

		public static VillagerPerkModel VillagerPerk(string name) =>
			FindEffectKind(GameData.Settings.villagersPerks, name, perk => perk.displayName.Text);

		public static CycleEffectModel CycleEffect(string name) =>
			FindEffectKind(GameData.Settings.cycleEffects, name, effect => effect.DisplayName);

		// By exact model name, then by a part of the model name, then by a part of the display
		// name.
		private static T FindEffectKind<T>(T[] models, string name, Func<T, string> displayName) where T : SO {
			foreach (var model in models)
				if (model != null && model.Name == name) return model;
			foreach (var model in models)
				if (model != null && EffectKindContains(model.Name, name)) return model;
			foreach (var model in models) {
				if (model == null) continue;
				string shown;
				try {
					shown = TextUtil.StripRichText(displayName(model));
				} catch (Exception) {
					continue;
				}
				if (EffectKindContains(shown, name)) return model;
			}
			return null;
		}

		private static bool EffectKindContains(string text, string part) =>
			!string.IsNullOrEmpty(text) && text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
	}
}
#endif
