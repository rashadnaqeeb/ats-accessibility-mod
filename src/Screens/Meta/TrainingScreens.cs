using System;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.WorldMap.UI.CustomGames;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// A training expedition (the game's CustomGamePopup): every setting of a settlement. One Tab
	/// stop per panel of the popup: difficulty, biome and seed; species; reputation and season
	/// lengths; blightrot; forest mysteries; trade towns; goods; embarkation bonuses; modifiers;
	/// then Load, Save, Embark and Close.
	///
	/// Left and Right change a number. On a good, Shift changes it by ten and Enter types it.
	/// </summary>
	public sealed class TrainingScreen: PopupScreen<CustomGamePopup> {
		private const int LargeStep = 10;

		public TrainingScreen() : base(titleKey: "meta.training.title", close: p => p.closeButton) { }

		public override bool IsPlayerWindow => true;

		protected override void Build(GraphBuilder b, CustomGamePopup popup) {
			b.BeginStop("general");
			var picker = popup.difficultyPicker;
			b.Dropdown(picker.dropdown, () => Loc.T("meta.difficulty")).WithDetails(Details.OfControl(picker.tooltipTrigger));
			b.Text(picker.modifierText);
			b.Dropdown(popup.biomePanel.dropdown, () => Loc.T("meta.biome"))
				.WithDetails(Details.OfText(() => popup.biomePanel.GetBiome().displayName.Text, () => popup.biomePanel.GetBiome().description.Text));
			b.TextField(popup.seedPanel.input, () => Loc.T("meta.training.seed"));
			b.Button(popup.seedPanel.button, () => Loc.T("meta.training.random_seed")).WithResult(() => popup.seedPanel.input.text);

			Begin(b, "species", "meta.training.species");
			foreach (var slot in popup.racesPanel.slots)
				b.Toggle(slot.toggle, () => slot.model.displayName.Text).WithDetails(Details.Of(() => slot.model));
			b.PopContext();

			Begin(b, "reputation", "meta.training.reputation");
			Option(b, popup.reputationPanel.reputation);
			Option(b, popup.reputationPanel.penalty);
			Option(b, popup.reputationPanel.penaltyRate);
			b.PopContext();

			Begin(b, "seasons", "meta.training.seasons");
			Option(b, popup.seasonsPanel.drizzle);
			Option(b, popup.seasonsPanel.clearance);
			Option(b, popup.seasonsPanel.storm);
			b.PopContext();

			b.BeginStop("blight");
			b.Toggle(popup.blightPanel.toggle, () => Loc.T("meta.training.blight"));
			Option(b, popup.blightPanel.footprint);
			Option(b, popup.blightPanel.corruption);

			Mysteries(b, popup.seasonalEffectsPanel);

			Begin(b, "towns", "meta.training.towns");
			foreach (var slot in popup.tradeTownsPanel.slots)
				b.Toggle(slot.toggle, () => slot.label.text).WithDetails(Details.OfControl(slot.trigger));
			b.PopContext();

			Begin(b, "goods", "meta.embark_goods");
			foreach (var slot in popup.goodsPanel.slots) Good(b, slot);
			b.PopContext();

			Begin(b, "bonuses", "meta.training.bonuses");
			foreach (var slot in popup.effectsPanel.slots)
				b.Toggle(slot.button, () => slot.isPicked, () => Spoken.Effect(slot.model)).WithDetails(Details.Of(() => slot.model));
			b.PopContext();

			Modifiers(b, popup.modifiersPanel);

			b.BeginStop("buttons");
			b.Button(popup.loadButton);
			b.Button(popup.saveButton);
			b.Button(popup.embarkButton);
			b.Close(popup.closeButton);
		}

		private static void Begin(GraphBuilder b, string stop, string labelKey)
			=> b.BeginStop(stop).PushContext(Loc.T(labelKey), Loc.T("common.role.list"));

		// One of the popup's sliders with a fixed set of values. The game writes name and value as
		// one text over the slider ("Drizzle: 02:00"), so that is the whole line.
		private static void Option(GraphBuilder b, FloatOptionsSliderPanel panel) {
			Func<string> text = () => panel.label.text;
			b.Slider(panel.slider, () => null, text).SearchText = text;
		}

		// Either a number of random mysteries of each kind, or a list the player picks in a popup
		// of its own.
		private static void Mysteries(GraphBuilder b, CustomGameSeasonalEffectsPanel panel) {
			Begin(b, "mysteries", "meta.history.mysteries");
			b.Toggle(panel.randomButton, () => Loc.T("meta.training.random"));
			if (panel.randomContent.activeSelf)
				b.Slider(panel.positiveSlider, () => null, () => panel.lowerText.text).SearchText = () => panel.lowerText.text;
			else {
				b.Button(panel.pickButton, () => ControlLabels.Of(panel.pickButton) ?? Loc.T("meta.training.pick"));
				foreach (var slot in panel.slots)
					b.Button(slot.button, () => slot.slot.model.DisplayName)
						.WithValue(() => MetaParts.Polarity(slot.slot.model.IsPositive))
						.WithDetails(Details.Of(() => slot.slot.model));
			}
			b.PopContext();
		}

		private static void Good(GraphBuilder b, CustomGameEmbarkGoodSlot slot) {
			Func<string> name = () => Spoken.GoodName(slot.good);
			var node = b.Stepper(name, () => slot.good.amount.ToString(), slot.minusButton, slot.plusButton);
			var step = node.OnAdjust;
			node.OnAdjust = (sign, large) => {
				if (!large) { step(sign, false); return; }
				int amount = Math.Max(0, Math.Min(MB.Settings.customGameConfig.maxEmbarkGoodsAmount, slot.good.amount + sign * LargeStep));
				if (!Set.Text(slot.input, amount.ToString())) ControlNodes.Refuse();
			};
			node.OnActivate = ControlNodes.TextField(slot.input, name).OnActivate;
			node.WithDetails(Details.Of(() => slot.good));
		}

		// The game's three foldable lists. Its fold buttons are the groups' own opening and closing.
		private static void Modifiers(GraphBuilder b, CustomGameModifiersPanel panel) {
			Begin(b, "modifiers", "meta.history.modifiers");
			b.TextField(panel.searchBar.inputField, () => Loc.T("meta.search"));
			b.Button(panel.searchBar.clearButton, () => Loc.T("meta.search.clear"));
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
			b.PopContext();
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
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				b.StartRow("layouts");
				b.Button(slot.button, () => string.IsNullOrWhiteSpace(slot.nameInput.text) ? slot.inputPlaceholder.text : slot.nameInput.text)
					.WithValue(() => slot.dateText.text);
				b.TextField(slot.nameInput, () => Loc.T("meta.name"));
				b.EndRow();
			}
			b.Close(popup.closeButton);
		}
	}
}
