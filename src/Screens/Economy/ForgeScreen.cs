using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings.UI.PerkCrafters;
using Eremite.View.HUD;
using UnityEngine.UI;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// The cornerstone forge. While it can still forge, three Tab stops: the parts (condition,
	/// effect, penalty, and what the penalty improves); the cornerstone they make, with its name
	/// and picture; and the price, the Forge button and Close. (The forge has no move button.)
	///
	/// Enter on a part opens the game's ring of choices, which has its own screen
	/// (<c>RadialMenuScreen</c>). After forging, the window starts afresh on the next cornerstone.
	///
	/// Once every cornerstone is forged the window lists them.
	/// </summary>
	public sealed class ForgeScreen: PopupScreen<PerkCrafterPopup> {
		public ForgeScreen() : base(close: p => p.hideButton) { }

		private static bool Active(PerkCrafterPopup popup) => popup.activeParent.activeSelf;

		// "Cornerstone Forge, Forging 1/3".
		protected override string Title(PerkCrafterPopup popup) {
			string name = popup.perkCrafter.BuildingModel.displayName.Text;
			return Active(popup) ? name + ", " + popup.chargesText.text : name;
		}

		// Each cornerstone is forged from a new set of parts, shown by the same controls.
		protected override object Subject(PerkCrafterPopup popup) => popup.perkCrafter.state.crafting;

		protected override void Build(GraphBuilder b, PerkCrafterPopup popup) {
			b.BeginStop("parts");
			b.Dialogue(popup, "Dialogue With Title");
			if (!Active(popup)) {
				Forged(b, popup);
				b.Close(popup.hideButton);
				return;
			}
			b.PushContext("", hint: SectionHints.Of(popup.resultSlot));
			Parts(b, popup);
			b.PopContext();

			b.BeginStop("result");
			Result(b, popup);

			b.BeginStop("forge");
			b.Line("economy:forge:price", () => Loc.T("common.pick.good", new {
					name = Spoken.GoodName(popup.priceSlot.good), need = popup.priceSlot.good.amount,
					have = GameMB.StorageService.Main.GetAmount(popup.priceSlot.good.name) }))
				.WithDetails(Details.Of(() => popup.priceSlot.good));
			// The name is read before the press: after it the window shows the next cornerstone.
			b.Button(popup.craftButton, () => GameData.Text("GameUI_PerkCrafterPanel_Button"))
				.WithResult(() => popup.perkCrafter.GetCurrentResult().DisplayName, name => Loc.T("economy.forge.forged", new { name }))
				.WithRefusal(() => EconomyParts.NotEnough(popup.priceSlot.good));
			b.Close(popup.hideButton);
		}

		// ---- the parts ----

		private static void Parts(GraphBuilder b, PerkCrafterPopup popup) {
			// Space on the count reads the game's help on forging (the "?" beside the result). It is
			// the section's hint too, so it is not repeated as a description.
			var help = popup.resultSlot.transform.Find("TooltipTrigger");
			var charges = b.Text(popup.chargesText);
			if (help != null) charges.WithControlDetails(help).NoDescription();
			b.Button(popup.hookButton.button, Condition)
				.WithValue(() => popup.hookButton.desc.text)
				.WithValue(() => Rating(popup, popup.hookButton.tierIcon, popup.CraftingState.GetPickedHook()))
				.WithDetails(Details.Of(() => new ATSAccessibility.UI.Tooltips.Renderers.HookDetails(popup.perkCrafter)));

			b.Button(popup.positiveButton.button, Effect)
				.WithValue(() => popup.positiveButton.desc.text)
				.WithValue(() => Rating(popup, popup.positiveButton.tierIcon, popup.positiveButton.current))
				.WithDetails(Details.Of(() => popup.perkCrafter.GetEffect(popup.positiveButton.current)));

			// With no penalty picked the game's text there says what one is for.
			var penalty = b.Button(popup.negativeButton.button, () => GameData.Text("GameUI_PerkCrafterPanel_Negative_Header"));
			if (popup.negativeButton.current == null)
				penalty.WithValue(() => Loc.T("economy.forge.no_penalty")).With(GraphNodes.TooltipPart(() => popup.negativeButton.desc.text));
			else
				penalty.WithValue(() => popup.negativeButton.desc.text)
					.WithDetails(Details.Of(() => popup.perkCrafter.GetEffect(popup.negativeButton.current)));

			// The line the game draws from the penalty to the part it improves. Only one of the two
			// is shown; the numbers on it appear once a penalty is picked.
			Link(b, popup.hookLink, Condition);
			Link(b, popup.effectLink, Effect);
		}

		private static string Condition() => GameData.Text("GameUI_PerkCrafterPanel_Hook_Header");
		private static string Effect() => GameData.Text("GameUI_PerkCrafterPanel_Positive_Header");

		// The stars on a part. The game hides them on the penalty.
		private static string Rating(PerkCrafterPopup popup, Image stars, Eremite.Model.Effects.TierState part)
			=> stars.enabled && part != null
				? Loc.T("economy.forge.rating", new { rating = part.tierIndex + 1, max = popup.Model.effectsElements.gradeIcons.Length })
				: null;

		private static void Link(GraphBuilder b, PerkCraftingLink link, System.Func<string> part) {
			if (!GraphBuilderControls.Shown(link)) return;
			b.AddItem(ControlNodes.Id(link), GraphNodes.Text(() => Loc.T("economy.forge.link", new { part = part() }))
				.WithValue(() => GraphBuilderControls.Shown(link.counter) ? link.counter.text : null));
		}

		// ---- the cornerstone ----

		private static void Result(GraphBuilder b, PerkCrafterPopup popup) {
			b.Line("economy:forge:result", () => popup.perkCrafter.GetCurrentResult().DisplayName)
				.WithValue(() => popup.resultSlot.desc.text)
				.WithDetails(Details.Of(() => popup.perkCrafter.GetCurrentResult()));
			b.TextField(popup.namePanel.inputField, () => Loc.T("economy.forge.name"));
			b.Button(popup.namePanel.randomButton, () => Loc.T("economy.forge.random_name")).StateText = () => popup.namePanel.inputField.text;
			b.Button(popup.resultSlot.button, () => Loc.T("economy.forge.picture"));
		}

		// ---- all forged ----

		private void Forged(GraphBuilder b, PerkCrafterPopup popup) {
			Reader(b, popup).Skip(popup.descText, popup.hideButton).On<EffectSlot>(slot => { }).Read(popup.nonActiveParent.transform);
			foreach (var slot in popup.resultsSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				b.AddItem(ControlNodes.Id(slot), GraphNodes.Text(() => slot.model.DisplayName)
					.With(GraphNodes.TooltipPart(() => slot.model.Description))
					.WithDetails(Details.Of(() => slot.model)));
			}
		}
	}
}
