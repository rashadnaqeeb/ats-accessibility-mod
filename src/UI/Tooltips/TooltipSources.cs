using System;
using System.Collections.Generic;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Characters.UI;
using Eremite.Model;
using Eremite.Sound;
using Eremite.View;
using Eremite.View.HUD;
using Eremite.View.HUD.Construction;
using Eremite.View.HUD.Orders;
using Eremite.View.HUD.Perks;
using Eremite.View.HUD.SeasonConditions;
using Eremite.View.HUD.TradeRoutes;
using Eremite.View.Menu.Pick;
using Eremite.View.UI;
using Eremite.View.UI.Wiki;
using Eremite.WorldMap.UI;
using Eremite.WorldMap.UI.CustomGames;
using Eremite.WorldMap.UI.ModifierPick;
using Eremite.WorldMap.UI.Perks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ATSAccessibility.UI.Tooltips {
	/// <summary>
	/// What the game's tooltip triggers and slots hold, by component type. Each entry reads one
	/// component at rest and returns the thing its tooltip is about: the game's own model, which
	/// then has a renderer, or the texts of a plain tooltip.
	///
	/// A trigger that is not listed still works: the reader sends it the pointer and reads the
	/// tooltip the game shows. An entry here is better where the slot holds a model, because the
	/// page then reads live and links to other things. Add the slot's class and the field that
	/// holds its model.
	/// </summary>
	public static class TooltipSources {
		private static readonly Dictionary<Type, Func<Component, object>> Resting = new Dictionary<Type, Func<Component, object>>();
		private static readonly Dictionary<Type, Func<Component, object>> Showing = new Dictionary<Type, Func<Component, object>>();

		private static void Rest<T>(Func<T, object> read) where T : Component => Resting[typeof(T)] = c => read((T)c);
		private static void Show<T>(Func<T, object> read) where T : Component => Showing[typeof(T)] = c => read((T)c);

		static TooltipSources() {
			// Plain text triggers. One without a description key shows its tooltip with the texts
			// the prefab holds, whatever its header key: that one is left to be driven and read.
			Rest<SimpleTooltipTrigger>(t => string.IsNullOrEmpty(t.descKey) ? null : Live(t, () => Plain(Key(t.headerKey), t.GetDesc())));
			// This one holds functions, which the game calls each time it shows the tooltip.
			Rest<SimpleTooltipRemoteTrigger>(t => Live(t, () => OfferValue(t) ?? Plain(t.headerSource?.Invoke(), t.descSource?.Invoke())));
			Rest<SimpleTooltipWorldTrigger>(t => string.IsNullOrEmpty(t.descKey) ? null : Plain(Key(t.headerKey), Key(t.descKey)));

			// Goods.
			Rest<GoodTooltipTrigger>(t => Some(t.good));
			Rest<GoodSlot>(s => Some(s.good));
			Rest<RangeGoodSlot>(s => Some(s.good));
			Rest<GoodsSetSlot>(s => s.set);
			Rest<TradeRouteGoodSlot>(s => s.good);
			Rest<GoodsHUDSlot>(s => s.model);
			Rest<WorldFieldResourceSlot>(s => s.good);
			Rest<CustomGameEmbarkGoodSlot>(s => Some(s.good));
			Rest<CycleEndCurrencySlot>(s => s.model != null ? s.model.good : null);

			// Effects, perks, modifiers.
			Rest<EffectSlot>(s => s.model);
			Rest<PerkSlot>(s => s.model == null ? null : s.state == null ? (object)s.model : new PerkDetails(s.model, s.state));
			Rest<Eremite.View.Menu.Pick.RewardPickSlot>(s => s.model);
			Rest<ModifierPickSlot>(s => s.model);
			Rest<SeasonSimpleEffectSlot>(s => s.model);
			Rest<SeasonConditionalEffectSlot>(s => s.model);
			Rest<StaticSeasonalEffectsSlot>(s => s.model);
			Rest<CyclePerkSlot>(s => s.state != null ? (object)s.state : s.model);
			Rest<CycleAbilitySlot>(s => s.model);
			// A cycle perk's slot carries a plain effect slot on the same object: the perk slot,
			// which knows the perk's state, answers for both.
			Rest<CycleEffectSlot>(s => s.GetComponent<CyclePerkSlot>() != null ? null : s.model);
			Rest<Eremite.Buildings.UI.Rainpunk.BuildingPerkSlot>(s => s.model == null ? null : new BuildingPerkDetails(s.model, s.building));
			Rest<Eremite.Buildings.UI.UpgradePerkSlot>(s => s.model == null ? null : new BuildingPerkDetails(s.model, s.building));
			Rest<UpgradePerkPreviewSlot>(s => s.model);
			Rest<VillagerPerkSlot>(s => s.model);

			// Buildings.
			Rest<BuildingSlot>(s => s.model);
			Rest<WildcardSlot>(s => s.model);
			Rest<ReputationRewardSlot>(s => s.model);
			Rest<SimpleBlueprintSlot>(s => s.model);
			Rest<IconBlueprintSlot>(s => s.model);
			Rest<StaticBuildingSlot>(s => s.model);
			Rest<BuildingLockedSlot>(s => s.model);

			// Species and needs.
			Rest<RacesHUDSlot>(s => s.race);
			Rest<NewcomersGroupSlot>(s => s.group);
			Rest<CustomGameRaceSlot>(s => s.model);
			Rest<NeedSlot>(s => s.need);
			Rest<NeedPreviewSlot>(s => s.model);
			Rest<RaceNeedSlot>(s => s.need == null ? null : s.race == null ? (object)s.need : new RaceNeed(s.race, s.need));
			Rest<RaceResolveEffectSlot>(s => s.effect == null ? null : s.race == null ? (object)s.effect : new RaceResolveEffect(s.race, s.effect));

			// The hostility indicator: its tooltip labels its numbers with a bar and a column.
			Rest<Eremite.View.HUD.Hostility.HostilityHUD>(h => HostilityDetails.Now);
			Show<Eremite.View.HUD.Hostility.HostilityTooltip>(t => HostilityDetails.Now);

			// Orders.
			Rest<ObjectiveSlot>(s => s.logic == null ? null : new OrderObjective(s.logic, s.state));

			// Trade routes and trends.
			Rest<TradeTownSlot>(s => s.state);
			Rest<ActiveRouteSlot>(s => s.state);
			Rest<Eremite.View.Trends.StorageOperationSlot>(s => s.operation);

			// The cornerstone forge: the condition picked, and each one its radial menu offers.
			Rest<HookPickButton>(b => b.perkCrafter == null ? null : new HookDetails(b.perkCrafter));
			Rest<HookRadialSlot>(s => s.perkCrafter == null || s.option == null ? null : new HookDetails(s.perkCrafter, s.option));

			// Outside a settlement: meta rewards, deeds, citadel upgrades. The rows of the
			// upgrades and deeds popups have no tooltip of their own and hold the model all the same.
			Rest<MetaRewardSlot>(s => s.model);
			Rest<MetaRewardSimpleSlot>(s => s.model);
			Rest<MetaRewardPreviewSlot>(s => s.model);
			Rest<Eremite.View.HUD.Result.MetaRewardProgressionSlot>(s => s.model);
			Rest<Eremite.View.HUD.Result.GoalProgressionSlot>(s => s.model);
			Rest<Eremite.WorldMap.UI.Goals.StaticGoalSlot>(s => s.goal);
			Rest<Eremite.WorldMap.UI.Goals.GoalSlot>(s => s.model);
			Rest<CapitalUpgradeButtonPreviewSlot>(s => s.model);
			Rest<CapitalUpgradePreviewSlot>(s => s.model);
			Rest<CapitalUpgradeSlot>(s => s.model);
			Rest<IronmanUpgradeSlot>(s => s.model);

			// The difficulty: the picker of the embark, custom game and daily expedition panels
			// with the biome it was set up for, and the settlement's indicator.
			Rest<DifficultyPicker>(p => DifficultyDetails.In(p, p.difficulty));
			Rest<DifficultyHUD>(h => GameData.InSettlement ? new DifficultyDetails(GameMB.BiomeService.Difficulty, GameMB.Biome) : null);
			// The tooltip keeps the biome's two configs, and hides the lines about forest
			// mysteries where the panel sets those itself.
			Show<DifficultyTooltip>(t => t.difficulty == null ? null : new DifficultyDetails(t.difficulty, t.seasonsConfig, t.config,
				t.negativeEffects.transform.parent.gameObject.activeSelf));

			// Tooltips that hold the model they show, for triggers not listed above.
			Show<BuildButtonTooltip>(t => t.model);
			Show<RaceSlotTooltip>(t => t.race);
			Show<EffectTooltip>(t => t.model);
			// A good's tooltip, unless the trigger replaced its texts with something else's.
			Show<GoodTooltip>(t => t.model != null && t.nameText.text == t.model.displayName.Text
				? (object)(t.amount > 1 ? new Good(t.model.Name, t.amount) : (object)t.model) : null);
			Show<PerkTooltip>(t => t.model == null ? null : t.state == null ? (object)t.model : new PerkDetails(t.model, t.state));
		}

		/// <summary>What the first known trigger or slot on this object holds, or null.</summary>
		public static object AtRest(GameObject target) {
			foreach (var behaviour in target.GetComponents<MonoBehaviour>()) {
				object held = AtRest(behaviour);
				if (held != null) return held;
			}
			return null;
		}

		/// <summary>What this component holds, when it is a known trigger or slot with something
		/// to show.</summary>
		public static object AtRest(MonoBehaviour behaviour) {
			if (behaviour == null || !behaviour.isActiveAndEnabled) return null;
			var read = Lookup(Resting, behaviour.GetType());
			if (read == null) return null;
			object held = read(behaviour);
			if (held is PlainDetails text && text.IsEmpty) return null;
			return Details.Knows(held) ? held : null;
		}

		/// <summary>The model a shown tooltip holds, when it is one that keeps it, or null.</summary>
		public static object Shown(Component tooltip) {
			var read = Lookup(Showing, tooltip.GetType());
			object held = read?.Invoke(tooltip);
			return Details.Knows(held) ? held : null;
		}

		/// <summary>Pointer-enter handlers that never show a tooltip: Unity's own controls and the
		/// game's buttons built on them (a highlight), and the game's hover sounds and
		/// animations. MultiButton is the exception among the controls: views hang their tooltips
		/// on its pointer-enter listeners, so it is one only when it has none.</summary>
		public static bool NeverATooltip(IPointerEnterHandler handler) {
			if (handler is MultiButton multi) return multi.onPointerEnter == null;
			if (handler is Selectable) return true;
			return handler is ButtonSound || handler is MultiButtonSound || handler is ButtonScaleAnimator
				|| handler is ButtonHighlightAnimator || handler is ButtonMaterial || handler is ButtonAdvMaterial;
		}

		// A subclass of a listed type is read as its base (SimpleKeybindTooltipTrigger).
		private static Func<Component, object> Lookup(Dictionary<Type, Func<Component, object>> table, Type type) {
			for (; type != null && type != typeof(MonoBehaviour); type = type.BaseType)
				if (table.TryGetValue(type, out var read)) return read;
			return null;
		}

		// The value of what is on one side of the trade: the game's tooltip there is bare numbers
		// ("12.50+ 3.10" and the Amber icon), goods at their worth plus the trader's margin.
		private static PlainDetails OfferValue(SimpleTooltipRemoteTrigger trigger) {
			var panel = trigger.GetComponentInParent<Eremite.Buildings.UI.Trade.TradingGoodsPanel>();
			if (panel == null || panel.priceTextTrigger != trigger || panel.Offer == null || !GameData.InSettlement) return null;
			string currency = GameData.Settings.tradeCurrency.displayName.Text;
			float worth = GameMB.TradeService.GetValueInCurrency(panel.Offer);
			if (panel.showSellValue)
				return Plain(null, Loc.T("tooltips.trade.offer_value", new { value = worth.ToString("n2"), currency }));
			float price = GameMB.TradeService.GetBuyValueInCurrency(panel.Offer);
			return Plain(null, Loc.T("tooltips.trade.offer_price", new {
				value = worth.ToString("n2"), margin = (price - worth).ToString("n2"), total = price.ToString("n2"), currency }));
		}

		private static string Key(string key) => string.IsNullOrEmpty(key) ? null : GameData.Text(key);

		private static PlainDetails Plain(string header, string body) => new PlainDetails(header, body);

		// A plain text whose page reads it again while the trigger lives, so a number in it
		// follows the game.
		private static PlainDetails Live(Component trigger, Func<PlainDetails> read) {
			var text = read();
			if (text != null) text.Again = () => trigger != null ? read() : null;
			return text;
		}

		private static object Some(Good good) => good.IsNone() ? null : (object)good;
	}
}
