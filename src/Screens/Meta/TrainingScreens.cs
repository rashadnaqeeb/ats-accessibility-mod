using System;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.View.HUD;
using Eremite.WorldMap.UI;
using Eremite.WorldMap.UI.CustomGames;
using UnityEngine;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// A training expedition (the game's CustomGamePopup): every setting of a settlement. After
	/// the strip of windows and currencies, one Tab stop per panel of the popup, each under the
	/// panel's own title: difficulty, biome and seed, where focus starts; species; reputation;
	/// season lengths; forest mysteries; blightrot; towns; goods; perks; modifiers; the saved
	/// templates; then Embark and Close.
	///
	/// Left and Right change a number. On a good, Shift changes it by ten and Enter types it.
	/// </summary>
	public sealed class TrainingScreen: PopupScreen<CustomGamePopup> {
		private const int LargeStep = 10;

		public TrainingScreen() : base(titleKey: "meta.training.title", close: p => p.closeButton) { }

		public override object InitialFocusStop => "general";

		// A neighbouring town, as its tooltip shows it: the biome, and the goods it wants (icons there).
		private static void Town(CustomGameTradeTownSlot slot) {
			var biome = slot.GetBiome();
			Details.OpenPage(doc => {
				doc.Heading(slot.label.text);
				doc.Line(biome.displayName.Text);
				if (MB.MetaPerksService.AreTradeRoutesEnabled())
					doc.List(GameData.Text("GameUI_TraderPanel_TradeRoutesPanel"),
						slot.town.faction.IsNone() ? biome.wantedGoods : MB.Settings.GetFaction(slot.town.faction).wantedGoods);
			});
		}

		protected override void Build(GraphBuilder b, CustomGamePopup popup) {
			b.TopMenu<CustomGamePopupButton>(popup);

			b.BeginStop("general");
			// What a training expedition is.
			b.Line(popup.content.Find("Desc"));
			var picker = popup.difficultyPicker;
			b.Dropdown(picker.dropdown, () => Title(picker)).WithDetails(Details.OfControl(picker));
			b.Text(picker.modifierText);
			b.Dropdown(popup.biomePanel.dropdown, () => Title(popup.biomePanel))
				.WithDetails(Details.OfText(() => popup.biomePanel.GetBiome().displayName.Text, () => popup.biomePanel.GetBiome().description.Text));
			b.TextField(popup.seedPanel.input, () => Title(popup.seedPanel));
			b.Button(popup.seedPanel.button, () => Loc.T("meta.training.random_seed")).WithResult(() => popup.seedPanel.input.text);

			Begin(b, "species", popup.racesPanel);
			foreach (var slot in popup.racesPanel.slots)
				b.Toggle(slot.toggle, () => slot.model.displayName.Text).WithDetails(Details.Of(() => slot.model))
					.WithRefusal(() => popup.racesPanel.picked.Count >= popup.racesPanel.GetMaxRacesAmount() ? Loc.T("meta.training.max_species") : null);
			End(b, popup.racesPanel);

			b.BeginStop("reputation");
			Option(b, popup.reputationPanel.reputation);
			Option(b, popup.reputationPanel.penalty);
			Option(b, popup.reputationPanel.penaltyRate);

			var seasons = popup.seasonsPanel.drizzle.transform.parent;
			Begin(b, "seasons", seasons);
			Option(b, popup.seasonsPanel.drizzle);
			Option(b, popup.seasonsPanel.clearance);
			Option(b, popup.seasonsPanel.storm);
			End(b, seasons);

			Mysteries(b, popup.seasonalEffectsPanel);

			b.BeginStop("blight");
			b.Toggle(popup.blightPanel.toggle, () => Title(popup.blightPanel));
			Option(b, popup.blightPanel.footprint);
			Option(b, popup.blightPanel.corruption);

			Begin(b, "towns", popup.tradeTownsPanel);
			foreach (var slot in popup.tradeTownsPanel.slots)
				b.Toggle(slot.toggle, () => slot.label.text).WithDetails(() => Town(slot))
					.WithRefusal(() => popup.tradeTownsPanel.picked.Count >= MB.Settings.customGameConfig.maxTradeTowns ? Loc.T("meta.training.max_towns") : null);
			End(b, popup.tradeTownsPanel);

			Begin(b, "goods", popup.goodsPanel);
			foreach (var slot in popup.goodsPanel.slots) Good(b, slot);
			End(b, popup.goodsPanel);

			Begin(b, "bonuses", popup.effectsPanel);
			foreach (var slot in popup.effectsPanel.slots)
				b.Toggle(slot.button, () => slot.isPicked, () => Spoken.Effect(slot.model)).WithDetails(Details.Of(() => slot.model));
			End(b, popup.effectsPanel);

			Modifiers(b, popup.modifiersPanel);

			var templates = popup.saveButton.transform.parent;
			Begin(b, "templates", templates);
			b.Button(popup.saveButton);
			b.Button(popup.loadButton);
			End(b, templates);

			b.BeginStop("buttons");
			b.Button(popup.embarkButton);
			b.Close(popup.closeButton);
		}

		// Every panel of the popup carries its name as a child called "Title", which no field holds.
		private static string Title(Component panel) {
			var title = panel.transform.Find("Title");
			return title != null ? Spoken.Texts(title) : null;
		}

		private static void Begin(GraphBuilder b, string stop, Component panel)
			=> b.BeginStop(stop).PushContext(Title(panel), Loc.T("common.role.list"));

		// Some panels have an icon whose tooltip explains them: the panel's last line.
		private static void End(GraphBuilder b, Component panel) {
			foreach (var info in panel.GetComponentsInChildren<SimpleTooltipTrigger>(false))
				if (info.name == "TooltipTrigger") b.Line(info, info.GetDesc);
			b.PopContext();
		}

		// One of the popup's sliders with a fixed set of values. A slider in a panel of its own has
		// the panel's title ("Impatience") and shows only a value; the others write their name and
		// value as one text ("Drizzle: 02:00"), which is then the whole line.
		private static void Option(GraphBuilder b, FloatOptionsSliderPanel panel) {
			Func<string> text = () => panel.label.text;
			b.Slider(panel.slider, () => Title(panel), text).SearchText = () => Title(panel) ?? text();
		}

		// Either a number of random mysteries of each kind, or a list the player picks in a popup
		// of its own.
		private static void Mysteries(GraphBuilder b, CustomGameSeasonalEffectsPanel panel) {
			Begin(b, "mysteries", panel);
			b.Toggle(panel.randomButton);
			if (panel.randomContent.activeSelf)
				b.Slider(panel.positiveSlider, () => null, () => panel.lowerText.text).SearchText = () => panel.lowerText.text;
			else {
				b.Button(panel.pickButton, () => ControlLabels.Of(panel.pickButton) ?? Loc.T("meta.training.pick"));
				foreach (var slot in panel.slots)
					b.Button(slot.button, () => slot.slot.model.DisplayName)
						.WithValue(() => MetaParts.Polarity(slot.slot.model.IsPositive))
						.WithDetails(Details.Of(() => slot.slot.model));
			}
			End(b, panel);
		}

		// A good's amount: a text field that Left and Right also step. Built over the field and not
		// as a stepper, whose live value would repeat what the edit has just said.
		private static void Good(GraphBuilder b, CustomGameEmbarkGoodSlot slot)
			=> b.Add(slot.input, () => {
				var node = ControlNodes.TextField(slot.input, () => Spoken.GoodName(slot.good));
				node.OnAdjust = (sign, large) => {
					if (!Step(slot, sign, large)) ControlNodes.Refuse();
				};
				// Not after Enter, which has just said that the edit began.
				node.StateText = ControlNodes.Unrefused(() => TextEntry.Active ? null : slot.input.text);
				return node.WithDetails(Details.Of(() => slot.good));
			});

		// One by the game's plus and minus buttons, ten by writing the amount in the field, within
		// the limits those buttons keep to.
		private static bool Step(CustomGameEmbarkGoodSlot slot, int sign, bool large) {
			if (!large) return Press.Left(sign > 0 ? slot.plusButton : slot.minusButton);
			int amount = Math.Max(0, Math.Min(MB.Settings.customGameConfig.maxEmbarkGoodsAmount, slot.good.amount + sign * LargeStep));
			return amount != slot.good.amount && Set.Text(slot.input, amount.ToString());
		}

		// The game's three foldable lists. Its fold buttons are the groups' own opening and closing.
		private static void Modifiers(GraphBuilder b, CustomGameModifiersPanel panel) {
			Begin(b, "modifiers", panel);
			b.TextField(panel.searchBar.inputField, () => Loc.T("meta.search"));
			b.Button(panel.searchBar.clearButton, () => Loc.T("meta.search.clear")).WithResult(() => Loc.T("common.search.cleared"));
			foreach (var category in panel.categorySlots) {
				if (!GraphBuilderControls.Shown(category)) continue;
				var header = GraphNodes.Group(() => category.label.text);
				header.OnExpand = header.OnCollapse = () => { if (!Press.Left(category.button)) ControlNodes.Refuse(); };
				b.BeginGroup(ControlNodes.Id(category), header, expanded: category.IsOn());
				foreach (var slot in panel.slots)
					if (slot.modifier != null && slot.modifier.type == category.type)
						b.Toggle(slot.toggle, () => slot.label.text)
							.WithValue(() => MetaParts.Polarity(slot.modifier.isPositive))
							.WithDetails(Details.Of(() => slot.GetEffect()));
				b.EndGroup();
			}
			End(b, panel);
		}
	}

	/// <summary>
	/// The saved layouts of training expeditions (the game's CustomGameLayoutsPopup), for saving
	/// or loading; the header says which. A layout reads its name and when it was last saved.
	/// Enter saves to it or loads it; Right of it is its name, to change.
	/// </summary>
	public sealed class LayoutsScreen: PopupScreen<CustomGameLayoutsPopup> {
		public LayoutsScreen() : base(title: p => p.header, close: p => p.closeButton) { }

		protected override void Build(GraphBuilder b, CustomGameLayoutsPopup popup) {
			for (int i = 0; i < popup.slots.Count; i++) {
				var slot = popup.slots[i];
				int number = i + 1;
				if (!GraphBuilderControls.Shown(slot)) continue;
				string Name() => string.IsNullOrWhiteSpace(slot.nameInput.text) ? Loc.T("meta.layouts.unnamed", new { number }) : slot.nameInput.text;
				b.StartRow("layouts");
				b.Button(slot.button, Name)
					.WithValue(() => slot.layout.lastChange == 0L ? Loc.T("meta.layouts.empty") : slot.dateText.text)
					.WithResult(Name, name => Loc.T(slot.isSave ? "meta.layouts.saved" : "meta.layouts.loaded", new { name }));
				b.TextField(slot.nameInput, () => Loc.T("meta.name"));
				b.EndRow();
			}
			b.Close(popup.closeButton);
		}
	}
}
