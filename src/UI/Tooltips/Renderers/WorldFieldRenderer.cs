using ATSAccessibility.UI.Controls;
using System.Collections.Generic;
using Eremite;
using Eremite.Controller;
using Eremite.Model;
using Eremite.Model.Goals;
using Eremite.WorldMap;
using UnityEngine;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// A hex of the world map, from the game's <see cref="WorldField"/>. It shows what the game's
	/// field tooltip shows, and picks the tooltip the way WorldMapTooltipsController does: a city
	/// or the capital, a seal, a modifier, a world event, a hidden point of interest, a field out
	/// of reach or sealed, or a field one can embark on. Where the field has a biome to settle,
	/// the biome's description and soil are added, which the game keeps for the embark panel.
	/// </summary>
	public sealed class WorldFieldRenderer: DetailsRenderer<WorldField> {
		private enum Kind {
			/// <summary>Not on the world map, or a field the map no longer holds.</summary>
			None,
			/// <summary>Under the fog with nothing on it: the game shows no tooltip.</summary>
			Unexplored,
			City,
			Seal,
			/// <summary>A modifier or event the fog still hides.</summary>
			HiddenObject,
			Modifier,
			Event,
			DemoLocked,
			CantReach,
			CantAffordSealed,
			Playable,
			/// <summary>Revealed, but not to be embarked on now: the game shows no tooltip.</summary>
			Other,
		}

		// Every service the renderer reads exists only while the world map is loaded.
		private static bool Ready(WorldField field) {
			if (field.State == null || field.Biome == null || GameData.Settings == null) return false;
			var world = WorldController.Instance;
			if (world == null || world.WorldServices == null || !world.WorldServices.Loaded) return false;
			if (!MetaFacts.Ready) return false;
			// A field object left over from a map that was generated anew.
			return MB.WorldStateService.Fields.ContainsKey(field.CubicPos);
		}

		// The order of WorldMapTooltipsController.OnPointerMovedOnField.
		private static Kind KindOf(WorldField field) {
			if (!Ready(field)) return Kind.None;
			var pos = field.CubicPos;
			var world = MB.WorldStateService;
			var map = WorldMB.WorldMapService;
			if (!map.IsRevealed(pos, 1)) {
				if (world.HasSeal(pos)) return Kind.Seal;
				return world.HasModifier(pos) || world.HasEvent(pos) ? Kind.HiddenObject : Kind.Unexplored;
			}
			if (field.IsCity() || field.IsCapitalField()) return Kind.City;
			if (world.HasSeal(pos)) return Kind.Seal;
			if (world.HasModifier(pos)) return ModifierOn(pos) != null ? Kind.Modifier : Kind.HiddenObject;
			if (world.HasEvent(pos)) {
				if (!map.CanReachEvent(field)) return Kind.CantReach;
				return EventOn(pos) != null ? Kind.Event : Kind.HiddenObject;
			}
			if (MB.Build.isDemo && !field.Biome.canBePickedInDemo) return Kind.DemoLocked;
			if (!map.HasAnyPathTo(field)) return Kind.CantReach;
			if (field.IsSealedBiome()) {
				var seal = NearbySeal(pos);
				if (seal == null) return Kind.Other;
				if (!WorldMB.WorldSealsService.CanAffordSeal(seal)) return Kind.CantAffordSealed;
			}
			return map.CanBePicked(field) ? Kind.Playable : Kind.Other;
		}

		// The modifier on a field, once the game has decided which one it is. Read without the
		// game's "revealed" getter, which picks one where none is set.
		private static ModifierModel ModifierOn(Vector3Int pos) {
			string model = MB.WorldStateService.GetModifier(pos).model;
			return model.IsNone() ? null : GameData.Settings.GetModifier(model);
		}

		private static WorldEventModel EventOn(Vector3Int pos) {
			string model = MB.WorldStateService.GetEvent(pos).model;
			return model.IsNone() ? null : GameData.Settings.GetWorldEvent(model);
		}

		/// <summary>What the player sees on a field: what stands on it, then the land. Nothing the fog
		/// hides.</summary>
		public static IEnumerable<object> Seen(WorldField field) {
			var kind = KindOf(field);
			if (kind == Kind.None || kind == Kind.Unexplored || kind == Kind.HiddenObject) yield break;
			if (field.IsCapitalField()) {
				yield return new Looks.LookKey("hexes/Citadel");
				yield break;
			}
			var pos = field.CubicPos;
			if (kind == Kind.Seal) yield return NearbySeal(pos);
			if (kind == Kind.Modifier) yield return ModifierOn(pos);
			if (kind == Kind.Event) yield return EventOn(pos);
			if (WorldMB.WorldMapService.IsRevealed(pos, 1)) yield return field.Biome;
		}

		// WorldStateService.GetNearbySeal, which throws where there is none.
		private static WorldSealModel NearbySeal(Vector3Int pos) {
			var world = MB.WorldStateService;
			if (world.HasSeal(pos)) return world.GetSealModel(pos);
			foreach (Vector3Int direction in Constants.CubicDirections)
				if (world.HasSeal(pos + direction)) return world.GetSealModel(pos + direction);
			return null;
		}

		// Every field of the capital shows the capital itself.
		private static Vector3Int CityPos(WorldField field) =>
			field.IsCapitalField() ? Vector3Int.zero : field.CubicPos;

		protected override string Name(WorldField field) {
			var kind = KindOf(field);
			switch (kind) {
				case Kind.None:
					return field.Biome != null ? field.Biome.displayName.Text : null;
				case Kind.Unexplored:
					return Loc.T("tooltips.worldfield.unexplored");
				case Kind.City:
					return MB.WorldStateService.GetDisplayNameFor(CityPos(field));
				case Kind.Seal:
					return NearbySeal(field.CubicPos).displayName.Text;
				case Kind.HiddenObject:
					return GameData.Text("WorldUI_FieldTooltip_HiddenObject_Header");
				case Kind.Modifier:
					return ModifierOn(field.CubicPos).effect.DisplayName;
				case Kind.Event:
					return EventOn(field.CubicPos).displayName.Text;
				default:
					return field.Biome.displayName.Text;
			}
		}

		protected override void Render(WorldField field, DetailsDoc doc) {
			var kind = KindOf(field);
			var pos = kind == Kind.None ? default : field.CubicPos;
			switch (kind) {
				case Kind.City:
					City(WorldMB.WorldMapService.GetField(CityPos(field)), doc);
					break;
				case Kind.Seal:
					Seal(NearbySeal(pos), doc);
					break;
				case Kind.HiddenObject:
					doc.Text(GameData.Text("WorldUI_FieldTooltip_HiddenObject_Desc"));
					break;
				case Kind.Modifier:
					Modifier(field, ModifierOn(pos), doc);
					break;
				case Kind.Event:
					doc.Text(GameData.Text("WorldUI_FieldTooltip_EventsGeneric_Desc"));
					break;
				case Kind.DemoLocked:
					doc.Text(GameData.Text("WorldUI_FieldTooltip_DemoLocked"));
					break;
				case Kind.CantReach:
					doc.Text(GameData.Text("WorldUI_FieldTooltip_OutOfReach"));
					if (!MB.WorldStateService.HasEvent(pos)) Biome(field, doc, withEffects: true);
					break;
				case Kind.CantAffordSealed:
					doc.Text(GameData.Text("WorldUI_FieldTooltip_CantAffordSealed", NearbySeal(pos).minFragmentsToStart));
					Biome(field, doc, withEffects: true);
					break;
				case Kind.Playable:
					Playable(field, doc);
					break;
				case Kind.Other:
					Biome(field, doc, withEffects: true);
					break;
			}
		}

		// WorldFieldCityTooltip: the name, the biome, and the goods the town wants once trade
		// routes are unlocked. The controller passes it no faction.
		private static void City(WorldField field, DetailsDoc doc) {
			doc.Line(field.Biome.displayName.Text);
			var wanted = field.Biome.wantedGoods;
			if (wanted == null || wanted.Length == 0 || !MB.MetaPerksService.AreTradeRoutesEnabled()) return;
			doc.List(Loc.T("tooltips.worldfield.wants"), wanted);
		}

		// WorldFieldSealTooltip, or the shorter WorldFieldIronmanSealTooltip in the Queen's Hand
		// trial, or the plain text the demo shows.
		private static void Seal(WorldSealModel seal, DetailsDoc doc) {
			if (MB.Build.isDemo) {
				doc.Text(GameData.Text("WorldUI_FieldTooltip_DemoLocked"));
				return;
			}
			bool ironman = MB.IsIronman;
			doc.Text(GameData.Text(ironman ? "WorldUI_FieldTooltip_IronmanSealDesc" : "WorldUI_FieldTooltip_SealDesc"));
			doc.Line(GameData.Text("WorldUI_FieldTooltip_Seal_Diff", seal.difficulty.GetDisplayName()));
			doc.Line(Loc.T("tooltips.worldfield.seal_requires", new {
				amount = seal.minFragmentsToStart, fragments = GameData.Text(Texts.SealFragments) }));
			if (ironman) return;

			var seals = WorldMB.WorldSealsService;
			bool completed = seals.WasAnySealEverCompleted()
				&& seal.difficulty.index <= seals.GetHighestWonSeal().difficulty.index;
			int years = completed
				? seal.bonusYearsPerCycle
				: seal.bonusYearsPerCycle - MB.WorldStateService.GetBonusGamesPerCycle();
			doc.Line(GameData.Text("WorldUI_FieldTooltip_Seal_Rewards",
				MB.TextsService.GetPercentage(seal.rewardsMultiplier.RoundToPerc())));
			doc.Line(GameData.Text("WorldUI_FieldPanel_ConsequenceDesc", years));
			if (completed) doc.Line(GameData.Text("GameUI_Orders_CompletedLower"));
		}

		// WorldFieldModifierTooltip: the effect's label and description, then the deed that asks
		// for this modifier. The rewards are what the map draws on the field itself.
		private static void Modifier(WorldField field, ModifierModel modifier, DetailsDoc doc) {
			var effect = modifier.effect;
			// The first line under the name opens the modifier's own page.
			bool linked = false;
			if (effect.label != null) {
				doc.Line(effect.label.displayName.Text, modifier);
				linked = doc.Lines.Count > 0 && doc.Lines[doc.Lines.Count - 1].Links.Count > 0;
			}
			string description = effect.IsPositive
				? effect.Description
				: effect.Description + "\n" + GameData.Text("WorldUI_FieldTooltip_RewardsSufix");
			foreach (string paragraph in TextUtil.Paragraphs(description)) {
				if (linked) doc.Line(paragraph);
				else doc.Line(paragraph, modifier);
				linked = true;
			}
			doc.Line(EffectFacts.Polarity(effect.IsPositive));
			if (!field.State.taken) Rewards(modifier.rewards, doc);

			WorldModifierRenderer.Goal(modifier, doc);
		}

		// WorldFieldTooltip: the least difficulty, the effects on the field, the Royal Resupply
		// counter, the seal fragments and the citadel resources a win here pays.
		private static void Playable(WorldField field, DetailsDoc doc) {
			var pos = field.CubicPos;
			var least = WorldMB.WorldMapService.GetMinDifficultyFor(field);
			doc.Line(GameData.Text("WorldUI_FieldTooltip_MinDifficulty", least.GetDisplayName()));
			// What that difficulty takes off the embarkation points, which the game shows only on
			// the embark screen.
			if (least.preparationPointsPenalty != 0)
				doc.Fact(Loc.T("worldmap.embark.points"), least.preparationPointsPenalty.ToString());
			Biome(field, doc, withEffects: false);
			int negative = Effects(field, doc, decide: true);
			doc.Heading(GameData.Text("WorldUI_FieldPanel_Rewards"));
			if (negative > 0) doc.Fact(GameData.Text("WorldUI_ModifierRewardsPopup_Header"), negative.ToString());

			// The tooltip counts the rewards at the difficulty last embarked with, if the field
			// allows one that low.
			var difficulty = least;
			int last = MB.MetaStateService.Gameplay.lastPickedDifficlty;
			foreach (DifficultyModel candidate in GameData.Settings.difficulties) {
				if (candidate == null || candidate.index != last) continue;
				if (least.index <= candidate.index) difficulty = candidate;
				break;
			}
			doc.Fact(GameData.Text(Texts.SealFragments), difficulty.sealFramentsForWin.ToString());
			Rewards(MB.MetaEconomyService.GetCurrenciesFor(pos, difficulty), doc);
		}

		// The biome a field would be settled in: its description and soil, and its effects where
		// the caller has not listed them.
		private static void Biome(WorldField field, DetailsDoc doc, bool withEffects) {
			var biome = field.Biome;
			doc.Text(biome.description.Text);
			doc.Fact(GameData.Text("WorldUI_FieldPanel_Soil"), biome.soilGrade.Text);
			if (withEffects) Effects(field, doc, decide: false);
		}

		// The effects on a field as the tooltip orders them: those of the modifiers within one
		// field, then the biome's own, the negative before the positive. Each line opens its
		// modifier or its effect. Returns the number of negative modifiers.
		private static int Effects(WorldField field, DetailsDoc doc, bool decide) {
			var lines = new List<KeyValuePair<EffectModel, object>>();
			int negativeModifiers = 0;
			foreach (string name in Influencing(field.CubicPos, decide)) {
				var modifier = name.IsNone() ? null : GameData.Settings.GetModifier(name);
				if (modifier == null || modifier.effect == null) continue;
				if (!modifier.effect.IsPositive) negativeModifiers++;
				lines.Add(new KeyValuePair<EffectModel, object>(modifier.effect, modifier));
			}
			if (field.Biome.effects != null)
				foreach (EffectModel effect in field.Biome.effects)
					if (effect != null) lines.Add(new KeyValuePair<EffectModel, object>(effect, effect));
			if (lines.Count == 0) return 0;

			doc.Heading(GameData.Text("WorldUI_FieldTooltip_EffectsHeader"));
			foreach (bool positive in new[] { false, true })
				foreach (var line in lines)
					if (line.Key.IsPositive == positive)
						doc.Line(Spoken.Join(EffectFacts.Polarity(positive), OrderRenderer.FullLine(line.Key)), new DetailLink(line.Value, line.Key.DisplayName));
			return negativeModifiers;
		}

		// The modifiers within one field of this one. The game's own getter decides those the fog
		// still hides: it picks a model, writes it to the save and counts it as seen. The game's
		// tooltip calls it only for a field that can be settled, and so does this, with
		// <paramref name="decide"/>. For any other field only what is decided and in view is read.
		private static IEnumerable<string> Influencing(Vector3Int pos, bool decide) {
			if (decide) return MB.WorldStateService.GetModifiersInfluencing(pos);
			var names = new List<string>();
			foreach (WorldModifierState state in MB.WorldStateService.Modifiers.Values)
				if (state.field.CubicDistanceTo(pos) <= 1 && !state.model.IsNone() && WorldMB.WorldMapService.IsRevealed(state.field, 1))
					names.Add(state.model);
			return names;
		}

		private static void Rewards(MetaCurrencyRef[] rewards, DetailsDoc doc) {
			if (rewards == null) return;
			var currencies = new List<MetaCurrency>();
			foreach (MetaCurrencyRef reward in rewards)
				if (reward != null) currencies.Add(reward.ToCurrency());
			Rewards(currencies, doc);
		}

		// Citadel resources, each opening the good behind it as the game's own slot does.
		private static void Rewards(List<MetaCurrency> currencies, DetailsDoc doc) {
			var given = new List<KeyValuePair<MetaCurrencyModel, int>>();
			foreach (MetaCurrency currency in currencies) {
				if (currency.IsNone()) continue;
				var model = GameData.Settings.GetMetaCurrency(currency.name);
				if (model != null && model.good != null) given.Add(new KeyValuePair<MetaCurrencyModel, int>(model, currency.amount));
			}
			doc.List(GameData.Text("WorldUI_FieldPanel_Rewards"), given,
				reward => GameData.Amount(reward.Value, reward.Key.DisplayName),
				reward => reward.Key.good);
		}

#if DEBUG
		/// <summary>The kind of tooltip a field gets, as a word, for the dev finders.</summary>
		internal static string KindName(WorldField field) => field == null ? null : KindOf(field).ToString();
#endif
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	public static partial class DetailsDev {
		/// <summary>The field at these cubic coordinates (z is -x-y; the capital is 0, 0), or
		/// null.</summary>
		public static Eremite.WorldMap.WorldField WorldField(int x, int y) {
			var fields = WorldFields();
			if (fields == null) return null;
			return fields.TryGetValue(new UnityEngine.Vector3Int(x, y, -x - y), out var field) ? field : null;
		}

		/// <summary>The first field of a kind: "capital", "city", "seal", "modifier", "event",
		/// "hidden" (a point of interest under the fog), "playable", "unreachable", "sealed"
		/// (cannot afford), "unexplored" or "other".</summary>
		public static Eremite.WorldMap.WorldField WorldFieldOfKind(string kind) {
			var fields = WorldFields();
			if (fields == null || kind == null) return null;
			string wanted = kind.Trim().ToLowerInvariant();
			foreach (var field in fields.Values) {
				if (field == null) continue;
				string found = WorldFieldKind(field);
				if (found == wanted) return field;
			}
			return null;
		}

		/// <summary>The kind of a field, in the words <see cref="WorldFieldOfKind"/> takes.</summary>
		public static string WorldFieldKind(Eremite.WorldMap.WorldField field) {
			switch (Renderers.WorldFieldRenderer.KindName(field)) {
				case "City": return field.IsCapitalField() ? "capital" : "city";
				case "Seal": return "seal";
				case "Modifier": return "modifier";
				case "Event": return "event";
				case "HiddenObject": return "hidden";
				case "Playable": return "playable";
				case "CantReach": return "unreachable";
				case "CantAffordSealed": return "sealed";
				case "DemoLocked": return "demo";
				case "Unexplored": return "unexplored";
				case "Other": return "other";
				default: return "none";
			}
		}

		private static System.Collections.Generic.Dictionary<UnityEngine.Vector3Int, Eremite.WorldMap.WorldField> WorldFields() {
			var world = Eremite.Controller.WorldController.Instance;
			if (world == null || world.WorldServices == null || !world.WorldServices.Loaded) return null;
			return world.WorldServices.WorldMapService.FieldsMap;
		}
	}
}
#endif
