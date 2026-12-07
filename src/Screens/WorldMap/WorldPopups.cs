using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Model;
using Eremite.Model.Meta;
using Eremite.View.HUD;
using Eremite.WorldMap.UI;
using Eremite.WorldMap.UI.CustomGames;
using Eremite.WorldMap.UI.ModifierPick;
using Eremite.WorldMap.UI.WorldEvents;
using UnityEngine;

namespace ATSAccessibility.Screens.WorldMap {
	/// <summary>What the world map's screens share that is theirs alone: the words for a cycle
	/// effect and for a citadel resource.</summary>
	internal static class WorldParts {
		/// <summary>A cycle effect as its slot shows it: the name and the amount on its icon.</summary>
		public static string CycleEffect(CycleEffectModel model)
			=> model == null ? null : Spoken.Join(model.DisplayName, model.GetAmountText());

		/// <summary>"12 Food Stockpiles": a citadel resource and its amount.</summary>
		public static string Currency(MetaCurrency currency) {
			if (NoCurrency(currency)) return null;
			var model = MB.Settings.GetMetaCurrency(currency.name);
			return model == null ? null : GameData.Amount(currency.amount, model.DisplayName);
		}

		// The game's own IsNone also answers true for a resource the player has none of, which the
		// currencies bar still shows, as 0.
		private static bool NoCurrency(MetaCurrency currency)
			=> string.IsNullOrEmpty(currency.name) || currency.name == MetaCurrency.None.name;

		/// <summary>The good behind a citadel resource: what the game's own tooltip for it shows.</summary>
		public static GoodModel CurrencyGood(MetaCurrency currency) {
			if (NoCurrency(currency)) return null;
			var model = MB.Settings.GetMetaCurrency(currency.name);
			return model != null ? model.good : null;
		}

		/// <summary>A citadel resource slot as a line, with the good's details on Space.</summary>
		public static NodeVtable Currency(this GraphBuilder b, MetaCurrencySlot slot)
			=> b.Line(slot, () => Currency(slot.currency)).WithDetails(Details.Of(() => CurrencyGood(slot.currency)));

		/// <summary>A cycle effect slot as a line, with the effect's details on Space.</summary>
		public static NodeVtable CycleEffect(this GraphBuilder b, CycleEffectSlot slot)
			=> b.Line(slot, () => CycleEffect(slot.model)).WithDetails(Details.Of(() => slot.model));
	}

	/// <summary>
	/// The Royal Resupply pick (the game's CycleEffectsPickPopup, driven by its
	/// ModifiersRewardsPopup controller): one reward for each negative modifier settled under.
	/// The same rewards are offered again for every pick still owed, so a pick says what was taken
	/// and how many remain.
	/// </summary>
	public sealed class CycleEffectsPickScreen: PopupScreen<CycleEffectsPickPopup> {
		public CycleEffectsPickScreen() : base(titleKey: "worldmap.resupply.title", close: p => p.closeButton) { }

		private static int Owed => MB.WorldStateService.Cycle.modifierRewardsToCollect;

		protected override void Build(GraphBuilder b, CycleEffectsPickPopup popup) {
			b.BeginStop("options");
			b.Line("worldmap:resupply:owed", () => Loc.T("worldmap.resupply.owed", new { count = Owed }));
			bool first = true;
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				if (first) b.SetStart(ControlNodes.Id(slot.button));
				first = false;
				b.Button(slot.button, () => slot.nameText.text)
					.WithValue(() => slot.model != null ? slot.model.Description : null)
					.WithDetails(Details.Of(() => slot.model))
					.WithResult(() => slot.nameText.text, name => Owed > 0
						? Loc.T("worldmap.resupply.picked_more", new { name, count = Owed })
						: Loc.T("common.pick.picked", new { name }));
			}
			b.BeginStop("buttons");
			b.Close(popup.closeButton);
		}
	}

	/// <summary>
	/// A world map event (WorldEventPopup): its story, then one button per decision. A decision
	/// the player cannot take says the game's own reason. Space on a decision reads what it costs
	/// and what it gives.
	/// </summary>
	public sealed class WorldEventScreen: PopupScreen<WorldEventPopup> {
		public WorldEventScreen() : base(title: p => p.nameText, close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, WorldEventPopup popup) {
			b.BeginStop("event");
			b.Text(popup.description);
			foreach (var decision in popup.buttons) {
				if (!GraphBuilderControls.Shown(decision)) continue;
				b.Button(decision.button, () => decision.text.text)
					.WithDetails(Details.OfControl(decision.trigger))
					.WithRefusal(() => decision.model != null && !decision.model.CanExecute(decision.index)
						? decision.model.GetExecutionBlockReason(decision.index)
						: null);
			}
			b.BeginStop("buttons");
			b.Close(popup.hideButton);
		}
	}

	/// <summary>What a world event's decision came to (WorldEventRewardsPopup): the outcome and the
	/// cycle effects it gives. Closing it takes them.</summary>
	public sealed class WorldEventRewardsScreen: PopupScreen<WorldEventRewardsPopup> {
		public WorldEventRewardsScreen() : base(title: p => p.header, close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, WorldEventRewardsPopup popup) {
			b.BeginStop("result");
			b.Text(popup.desc);
			foreach (var slot in popup.cycleEffectsSlots) b.CycleEffect(slot);
			b.BeginStop("buttons");
			b.Close(popup.hideButton);
		}
	}

	/// <summary>
	/// Choosing the modifier a world event puts on a field (ModifierPickPopup). Three Tab stops:
	/// the search (a name to type and a kind), the modifiers, then Confirm and Close. Enter on a
	/// modifier marks it, Enter again unmarks it; Confirm takes the marked one. A modifier the
	/// field cannot have says the game's reason.
	/// </summary>
	public sealed class ModifierPickScreen: PopupScreen<ModifierPickPopup> {
		public ModifierPickScreen() : base(titleKey: "worldmap.modifierpick.title", close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, ModifierPickPopup popup) {
			var search = popup.searchBar;
			b.BeginStop("search");
			b.TextField(search.inputField, () => Loc.T("worldmap.pick.search"));
			b.Button(search.clearButton, () => Loc.T("worldmap.pick.clear"));
			b.Dropdown(search.typeDropdown, () => Loc.T("worldmap.modifierpick.kind"));

			b.BeginStop("modifiers");
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot) || slot.model == null) continue;
				var model = slot.model;
				// The game fills the same slots again after a search: focus follows the modifier.
				b.AddItem(ControlId.Referenced(model, "worldmap:modifier:" + model.Name),
					ControlNodes.Choice(slot.button, () => popup.currentModel == model, () => slot.nameText.text)
						.WithDetails(Details.Of(model))
						.WithRefusal(() => slot.CanBePicked() ? null : slot.GetBlockedTooltipDesc()));
			}

			b.BeginStop("buttons");
			b.Button(popup.confirmButton)
				.WithValue(() => popup.currentModel != null ? popup.currentModel.effect.DisplayName : null);
			b.Close(popup.hideButton);
		}
	}

	/// <summary>
	/// Choosing a custom game's forest mysteries (SeasonalEffectsPickPopup, opened from the
	/// training expedition's window). The search, then the mysteries as switches, then Confirm
	/// with the count, and Cancel.
	/// </summary>
	public sealed class SeasonalEffectsPickScreen: PopupScreen<SeasonalEffectsPickPopup> {
		public SeasonalEffectsPickScreen() : base(titleKey: "worldmap.seasonalpick.title", close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, SeasonalEffectsPickPopup popup) {
			var search = popup.searchBar;
			b.BeginStop("search");
			b.TextField(search.inputField, () => Loc.T("worldmap.pick.search"));
			b.Button(search.clearButton, () => Loc.T("worldmap.pick.clear"));

			b.BeginStop("effects");
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot) || slot.effect == null) continue;
				var effect = slot.effect;
				b.AddItem(ControlId.Referenced(effect, "worldmap:seasonal:" + effect.name),
					ControlNodes.Toggle(slot.button, () => popup.IsPicked(effect), () => slot.nameText.text)
						.WithDetails(Details.Of(() => MB.Settings.GetSeasonalEffect(effect.name))));
			}

			b.BeginStop("buttons");
			b.Button(popup.confirmButton).WithValue(() => popup.picksText.text);
			b.Button(popup.hideButton, () => ControlLabels.Of(popup.hideButton) ?? Loc.T("worldmap.pick.cancel"));
		}
	}

	/// <summary>
	/// The end of a cycle (WorldCycleEndPopup): what the cycle earned, then Confirm, which ends
	/// it and makes a new world. Escape closes the summary and ends nothing.
	/// </summary>
	public sealed class WorldCycleEndScreen: PopupScreen<WorldCycleEndPopup> {
		public WorldCycleEndScreen() : base(close: p => p.closeButton) { }

		protected override void Build(GraphBuilder b, WorldCycleEndPopup popup) {
			b.BeginStop("summary");
			Reader(b, popup)
				.Skip(popup.closeButton, popup.confirmButton)
				.On<CapitalUpgradePreviewSlot>(slot => b.Line(slot, () => slot.model != null ? slot.model.displayName.Text : null)
					.WithDetails(Details.OfControl(slot)))
				.On<CycleEndCurrencySlot>(slot => b.Line(slot, () => Currency(slot)).WithDetails(Details.Of(() => slot.model != null ? slot.model.good : null)))
				.On<MetaCurrencySlot>(slot => b.Currency(slot))
				.On<SealFragmentsSlot>(slot => b.Line(slot, () => WorldReadouts.Fragments(slot.counter.text)))
				.Read(Content(popup));
			b.BeginStop("buttons");
			b.Button(popup.confirmButton);
			b.Close(popup.closeButton);
		}

		// A citadel resource over the cycle: what it earned, what the upgrades bought with it
		// cost, and what is left.
		private static string Currency(CycleEndCurrencySlot slot) {
			if (slot.model == null) return null;
			return Loc.T("worldmap.cycleend.currency", new {
				name = slot.model.DisplayName,
				gained = slot.gained.text,
				spent = slot.spent.text,
				left = slot.left.text,
			});
		}
	}
}
