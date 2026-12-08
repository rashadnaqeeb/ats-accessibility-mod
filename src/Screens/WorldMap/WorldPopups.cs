using System.Collections.Generic;
using ATSAccessibility.Screens.Meta;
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
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.WorldMap {
	/// <summary>What the world map's screens share: the words for a cycle effect and for a citadel
	/// resource, and the texts the game's views keep in no field.</summary>
	internal static class WorldParts {
		/// <summary>The text at a path under an object, or null. For the headings and notes of the
		/// game's views that no field of the view class holds: the name in the hierarchy is the only
		/// way to them.</summary>
		public static TMP_Text TextAt(Transform root, string path) {
			var found = root != null ? root.Find(path) : null;
			return found != null ? found.GetComponent<TMP_Text>() : null;
		}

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

		/// <summary>The words a search field shows while empty ("Search..."): its name.</summary>
		public static string Placeholder(TMP_InputField field) {
			var text = field.placeholder as TMP_Text;
			return text != null ? text.text : null;
		}

		/// <summary>A citadel resource slot as a line, with the good's details on Space.</summary>
		public static NodeVtable Currency(this GraphBuilder b, MetaCurrencySlot slot)
			=> b.Line(slot, () => Currency(slot.currency)).WithThing(() => CurrencyGood(slot.currency));

		/// <summary>A cycle effect slot as a line, with the effect's details on Space.</summary>
		public static NodeVtable CycleEffect(this GraphBuilder b, CycleEffectSlot slot)
			=> b.Line(slot, () => CycleEffect(slot.model)).WithThing(() => slot.model);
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
			b.Dialogue(popup, "Dialogue");
			b.Text(WorldParts.TextAt(popup.content, "Footnote"));
			b.Line("worldmap:resupply:owed", () => Loc.T("worldmap.resupply.owed", new { count = Owed }));
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var option = slot;
				b.Button(slot.button, () => option.nameText.text)
					// The card's own description.
					.WithValue(() => option.effectSlot.desc != null ? option.effectSlot.desc.text : null)
					.WithThing(() => option.model)
					.WithResult(() => option.nameText.text, name => Owed > 0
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

		public override IEnumerable<object> LookThings { get { yield return View?.worldEvent?.model; } }

		protected override void Build(GraphBuilder b, WorldEventPopup popup) {
			b.BeginStop("event");
			b.Text(popup.description);
			foreach (var decision in popup.buttons) {
				if (!GraphBuilderControls.Shown(decision)) continue;
				b.Button(decision.button, () => decision.text.text)
					.WithControlDetails(decision.trigger)
					.WithRefusal(() => decision.model != null && !decision.model.CanExecute(decision.index)
						? decision.model.GetExecutionBlockReason(decision.index)
						: null);
			}
			b.BeginStop("buttons");
			b.Close(popup.hideButton);
		}
	}

	/// <summary>What a world event's decision came to (WorldEventRewardsPopup): the outcome and the
	/// cycle effects it gives. OK, or Escape, closes it and takes them.</summary>
	public sealed class WorldEventRewardsScreen: PopupScreen<WorldEventRewardsPopup> {
		public WorldEventRewardsScreen() : base(title: p => p.header, close: p => p.hideButton) { }

		public override IEnumerable<object> LookThings { get { yield return View?.model; } }

		protected override void Build(GraphBuilder b, WorldEventRewardsPopup popup) {
			b.BeginStop("result");
			b.Text(popup.desc);
			var title = WorldParts.TextAt(popup.content, "RewardsHeader");
			if (title != null) b.PushContext(title.text);
			foreach (var slot in popup.cycleEffectsSlots) b.CycleEffect(slot);
			if (title != null) b.PopContext();
			b.BeginStop("buttons");
			b.Button(popup.hideButton);
		}
	}

	/// <summary>
	/// Choosing the modifier a world event puts on a field (ModifierPickPopup). Three Tab stops:
	/// the search (a name to type and a kind), the modifiers, then Confirm and Close. Enter on a
	/// modifier marks it, Enter again unmarks it; Confirm takes the marked one. A modifier the
	/// field cannot have says the game's reason.
	/// </summary>
	public sealed class ModifierPickScreen: PopupScreen<ModifierPickPopup> {
		public ModifierPickScreen() : base(close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, ModifierPickPopup popup) {
			var search = popup.searchBar;
			b.BeginStop("search");
			b.TextField(search.inputField, () => WorldParts.Placeholder(search.inputField));
			b.Button(search.clearButton, () => Loc.T("meta.search.clear")).WithResult(() => Loc.T("common.search.cleared"));
			b.Dropdown(search.typeDropdown, () => Loc.T("worldmap.modifierpick.kind"));

			b.BeginStop("modifiers");
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot) || slot.model == null) continue;
				var model = slot.model;
				// The game fills the same slots again after a search: focus follows the modifier.
				b.AddItem(ControlId.Referenced(model, "worldmap:modifier:" + model.Name),
					ControlNodes.Choice(slot.button, () => popup.currentModel == model, () => slot.nameText.text)
						.WithValue(() => MetaParts.Polarity(model.effect.IsPositive), live: false)
						.WithThing(() => model)
						.WithResult(() => Loc.T(popup.currentModel == model ? "common.state.selected" : "choices.limit.unmarked"))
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
	/// training expedition's window). The search, then the mysteries as switches, then the pick
	/// button with the count, and Close, which keeps the mysteries as they were.
	/// </summary>
	public sealed class SeasonalEffectsPickScreen: PopupScreen<SeasonalEffectsPickPopup> {
		public SeasonalEffectsPickScreen() : base(close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, SeasonalEffectsPickPopup popup) {
			var search = popup.searchBar;
			b.BeginStop("search");
			b.TextField(search.inputField, () => WorldParts.Placeholder(search.inputField));
			b.Button(search.clearButton, () => Loc.T("meta.search.clear")).WithResult(() => Loc.T("common.search.cleared"));

			b.BeginStop("effects");
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot) || slot.effect == null) continue;
				var effect = slot.effect;
				b.AddItem(ControlId.Referenced(effect, "worldmap:seasonal:" + effect.name),
					ControlNodes.Toggle(slot.button, () => popup.IsPicked(effect), () => slot.nameText.text)
						// The colour of the slot's frame.
						.WithValue(() => MetaParts.Polarity(MB.Settings.GetSeasonalEffect(effect.name).IsPositive), live: false)
						.WithThing(() => MB.Settings.GetSeasonalEffect(effect.name)));
			}

			b.BeginStop("buttons");
			b.Button(popup.confirmButton).WithValue(() => popup.picksText.text);
			b.Close(popup.hideButton);
		}
	}

	/// <summary>
	/// The end of a cycle (WorldCycleEndPopup). Tab stops as the summary lays them out: the seal
	/// contracts for the next cycle (switches), what the citadel unlocked this cycle, the level,
	/// the cycle's numbers, what the seal fragments pay, and the button that ends the cycle and
	/// makes a new world. Escape closes the summary and ends nothing.
	/// </summary>
	public sealed class WorldCycleEndScreen: PopupScreen<WorldCycleEndPopup> {
		public WorldCycleEndScreen() : base(close: p => p.closeButton) { }

		protected override void Build(GraphBuilder b, WorldCycleEndPopup popup) {
			var content = Content(popup);
			b.BeginStop("summary");
			// The game opens this summary, and ends the cycle from it, however many years are left. So
			// that comes first. The line is always here and focus starts on it: never on the button that
			// ends the cycle, even while the game is still filling the summary in.
			b.Line("worldmap:cycleend:left", WorldReadouts.Left);
			b.SetStart(ControlId.Structural("worldmap:cycleend:left"));
			b.Text(popup.desc);
			Contracts(b, content.GetComponentInChildren<SealContractsPanel>(false));
			Unlocks(b, popup);
			Level(b, popup.levelPanel);
			Stats(b, content.GetComponentInChildren<CycleStatsPanel>(false));
			Rewards(b, content.GetComponentInChildren<CycleRewardsPanel>(false));
			b.BeginStop("buttons");
			b.Button(popup.confirmButton);
			b.Close(popup.closeButton);
		}

		// The header a block of the summary carries, as the block's name.
		private static void Begin(GraphBuilder b, string stop, Component panel) {
			b.BeginStop(stop);
			var title = WorldParts.TextAt(panel.transform, "BG/Header");
			b.PushContext(title != null ? title.text : "");
		}

		// Which seals the next cycle may offer: a switch each, with the game's own words for
		// what the seal asks, or for why it cannot be switched now.
		private static void Contracts(GraphBuilder b, SealContractsPanel panel) {
			if (panel == null || !GraphBuilderControls.Shown(panel)) return;
			Begin(b, "contracts", panel);
			// Until a high enough seal is reforged the game covers the list and says so. The cover is
			// all that keeps the mouse off the switches, so under it the seals are plain lines.
			bool locked = panel.lockedContent.activeInHierarchy;
			if (locked) b.Line(panel.trigger, panel.GetTooltipDesc);
			foreach (var slot in panel.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var seal = slot;
				if (locked) {
					b.Line(slot, () => seal.label.text);
					continue;
				}
				b.Toggle(slot.toggle, () => seal.label.text)
					.WithDetails(Details.OfText(() => seal.label.text, seal.GetTooltipDesc))
					.WithLook(() => seal.model)
					.WithRefusal(() => seal.IsInteractable() ? null : seal.GetTooltipDesc());
			}
			b.PopContext();
		}

		private static void Unlocks(GraphBuilder b, WorldCycleEndPopup popup) {
			CapitalUpgradePreviewSlot first = null;
			foreach (var slot in popup.slots)
				if (GraphBuilderControls.Shown(slot)) { first = slot; break; }
			if (first == null) return;
			b.BeginStop("unlocks");
			var title = WorldParts.TextAt(Content(popup), "Unlocks Content/BG/Header");
			b.PushContext(title != null ? title.text : "");
			foreach (var slot in popup.slots) {
				if (slot == null || slot.model == null) continue;
				var upgrade = slot;
				b.Line(slot, () => Spoken.Join(
						MB.IsIronman && !string.IsNullOrEmpty(upgrade.model.ironmanDisplayName.Text)
							? upgrade.model.ironmanDisplayName.Text
							: upgrade.model.displayName.Text,
						UpgradeLevel(upgrade.model)))
					.WithControlDetails(upgrade);
			}
			b.PopContext();
		}

		// A citadel building's upgrades share its name: the level tells them apart, in the words of
		// the game's own tooltip for the upgrade ("Level 3").
		private static string UpgradeLevel(Eremite.WorldMap.CapitalUpgradeModel model) {
			int level = WorldMB.CapitalService.GetUpgradeLevel(model);
			return level > 0 ? GameData.Text("WorldUI_CapitalStructure_Level", level) : null;
		}

		private static void Level(GraphBuilder b, WorldCycleEndLevelPanel panel) {
			if (panel == null || !GraphBuilderControls.Shown(panel)) return;
			Begin(b, "level", panel);
			b.Text(panel.level);
			b.Line(panel.progressBar, () => Loc.T("worldmap.cycleend.exp", new {
				exp = Mathf.RoundToInt(panel.progressBar.value),
				target = Mathf.RoundToInt(panel.progressBar.maxValue),
			}));
			b.Text(panel.gainedExp);
			b.PopContext();
		}

		private static void Stats(GraphBuilder b, CycleStatsPanel panel) {
			if (panel == null || !GraphBuilderControls.Shown(panel)) return;
			Begin(b, "stats", panel);
			foreach (var value in new[] { panel.gamesWon, panel.gamesLost, panel.totalSealFragments,
				panel.spentSealFragments, panel.positiveModifiers, panel.negativeModifiers }) {
				if (value == null) continue;
				var number = value;
				// Each number sits beside its own label.
				var name = WorldParts.TextAt(value.transform.parent, "Label");
				b.Line(value, () => name != null
					? Loc.T("worldmap.fact", new { label = name.text, value = number.text })
					: number.text);
			}
			b.PopContext();
		}

		// What the cycle pays: for the seal reforged in it, if any, and for the fragments left.
		private static void Rewards(GraphBuilder b, CycleRewardsPanel panel) {
			if (panel == null || !GraphBuilderControls.Shown(panel)) return;
			Begin(b, "rewards", panel);
			if (panel.sealRewardsContent.activeInHierarchy) {
				b.Line(panel.sealTooltipTrigger, panel.GetSealTooltipHeader)
					.WithDetails(Details.OfText(panel.GetSealTooltipHeader, panel.GetSealTooltipDesc))
					.WithLook(() => panel.sealIcon);
				foreach (var slot in panel.sealRewards) b.Currency(slot);
			}
			b.Line(panel.sealFragments, () => WorldReadouts.Fragments(panel.sealFragments.counter.text))
				.WithControlDetails(panel.sealFragments);
			foreach (var slot in panel.fragmentsRewards) b.Currency(slot);
			b.PopContext();
		}
	}
}
