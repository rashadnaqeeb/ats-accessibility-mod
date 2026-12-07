using ATSAccessibility.Screens.Settlement;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings.UI.Altars;
using Eremite.Model;
using TMPro;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// The Forsaken Altar. With a pick to make during the storm it has four Tab stops: the
	/// cornerstones on offer; the citadel resources that may be spent; the villagers that may be
	/// spent; and Skip, moving the building and Close.
	///
	/// A cornerstone costs an amount of citadel resources, and villagers too while "Pay with Blood"
	/// is on (they die). The resource and species lines are switches: the game takes the payment
	/// only from those that are on, and the total of those is the stop's first line. Each switch
	/// says the new total.
	///
	/// Picking at the cornerstone limit opens the game's popup for removing one first. When another
	/// pick follows, the window starts afresh on it.
	///
	/// At any other time the window is the game's text saying the altar is inactive.
	/// </summary>
	public sealed class AltarScreen: PopupScreen<AltarPanel> {
		public AltarScreen() : base(close: p => p.hideButton) { }

		private static bool Active(AltarPanel panel) => panel.activeContent.activeSelf;

		protected override string Title(AltarPanel panel) => panel.altar.BuildingModel.displayName.Text;

		// The game fills the same slots with the next pick.
		protected override object Subject(AltarPanel panel) => Active(panel) ? panel.State.currentPick : null;

		protected override void Build(GraphBuilder b, AltarPanel panel) {
			if (Active(panel)) {
				Effects(b, panel);
				Currencies(b, panel);
				Villagers(b, panel);
				b.BeginStop("buttons");
				Skip(b, panel);
			} else {
				Reader(b, panel).Skip(panel.hideButton, panel.moveButton).Read(panel.inactiveContent.transform);
				// When it next has something to offer, which the game only marks on the reputation bar.
				if (!GameMB.AltarService.HasActivePick())
					b.Line("economy:altar:next", () => {
						int reputation = StatusStop.NextAltarCharge();
						return reputation > 0 ? Loc.T("economy.altar.next", new { reputation }) : Loc.T("economy.altar.none");
					});
			}
			b.Move(panel.moveButton);
			b.Close(panel.hideButton);
		}

		// ---- the cornerstones ----

		private void Effects(GraphBuilder b, AltarPanel panel) {
			b.BeginStop("effects");
			b.Dialogue(panel.activeContent.transform.Find("Dialogue With Title"), panel);
			bool first = true;
			foreach (var slot in panel.effectsSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				if (first) b.SetStart(ControlNodes.Id(slot.button));
				first = false;
				b.Button(slot.button, () => slot.nameText.text)
					.WithValue(() => slot.priceText.text)
					// The button reads "Upgrade" when the pick replaces a cornerstone the player has.
					.WithValue(() => slot.IsUpgrade() ? slot.buttonText.text : null)
					.With(GraphNodes.TooltipPart(() => slot.desc.text))
					.WithDetails(Details.Of(() => slot.model.upgradedEffect))
					.OnActivate = () => Pick(panel, slot);
			}
		}

		// A pick asked for at the cornerstone limit: what was asked for and the charge count then.
		// The game makes the pick only after its removal popup, and then closes this window or
		// turns it to the next pick, so the result is said when the screen leaves (OnPop).
		private string _asked;
		private int _askedAt;

		// At the cornerstone limit the click only opens the popup for removing one: nothing is
		// picked yet, and that popup speaks for itself.
		private void Pick(AltarPanel panel, AltarEffectSlot slot) {
			int picks = panel.State.lastPickedCharge;
			string name = slot.nameText.text;
			_asked = null;
			if (!EconomyParts.Click(slot.button, () => Unaffordable(slot.model))) return;
			if (panel.State.lastPickedCharge != picks) {
				Tts.Speak(Loc.T("common.pick.picked", new { name }), interrupt: true);
			} else {
				_asked = name;
				_askedAt = picks;
			}
		}

		public override void OnPop() {
			string asked = _asked;
			_asked = null;
			// Queued: it follows what the removal popup said. (Also runs when the module unloads.)
			if (asked != null && Eremite.Controller.GameController.IsGameActive && GameMB.StateService.Altar.lastPickedCharge != _askedAt)
				Tts.Speak(Loc.T("common.pick.picked", new { name = asked }));
		}

		// The two halves of the game's own check, in its order.
		private static string Unaffordable(AltarEffectModel model) {
			var altar = GameMB.AltarService;
			if (altar.CanBuy(model)) return null;
			return EconomyParts.NotEnough(altar.SumAllowedMetaValue() < altar.GetFullMetaPriceFor(model)
				? Loc.T("tooltips.icon.citadel_resources")
				: Loc.T("tooltips.icon.villagers"));
		}

		// ---- what may be spent ----

		private static void Currencies(GraphBuilder b, AltarPanel panel) {
			b.BeginStop("currencies").PushContext(Loc.T("economy.altar.spend"), Loc.T("common.role.list"));
			b.Text(panel.currencyText);
			foreach (var slot in panel.currencySlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var node = b.Toggle(slot.button, () => GameMB.AltarService.IsAllowed(slot.model),
					() => Loc.T("common.pick.counted", new { name = slot.model.DisplayName, count = slot.counter.text }));
				SayTotal(node, panel.currencyText);
				node.WithDetails(Details.Of(() => slot.model.good));
			}
			b.PopContext();
		}

		private static void Villagers(GraphBuilder b, AltarPanel panel) {
			b.BeginStop("villagers");
			// The villagers that may be spent in all are a bare number beside the switch.
			b.Toggle(panel.villagersToggle, BloodPrice).WithValue(() => panel.villagersText.text);
			foreach (var slot in panel.raceSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				// A species not met yet is a padlock. The game takes a click on it without
				// showing anything for it, so it is no switch here.
				if (!slot.IsReavled()) {
					b.AddItem(ControlNodes.Id(slot.button), GraphNodes.Text(() => Loc.T("economy.altar.unknown_species")));
					continue;
				}
				Species(b, panel, slot);
			}
		}

		// With "Pay with Blood" off the game greys the species over: none is spent, whatever its
		// switch says.
		private static void Species(GraphBuilder b, AltarPanel panel, AltarRaceSlot slot) {
			var node = b.Toggle(slot.button, () => GameMB.AltarService.IsAllowed(slot.model),
				() => Loc.T("common.pick.counted", new { name = slot.model.displayName.Text, count = slot.counter.text }));
			node.WithDetails(Details.Of(() => slot.model));
			if (!panel.villagersBlend.activeSelf) {
				SayTotal(node, panel.villagersText);
				return;
			}
			node.With(GraphNodes.DisabledPart(() => !panel.villagersBlend.activeSelf));
			node.StateText = null;
			node.OnActivate = () => Tts.Speak(Loc.T("economy.altar.blood_off", new { name = BloodPrice() }), interrupt: true);
		}

		private static string BloodPrice() => GameData.Text("GameUI_AltarPanel_BloodPrice");

		// A switch changes what is available in all: "off, 230 citadel resources".
		private static void SayTotal(NodeVtable node, TMP_Text total) {
			var state = node.StateText;
			node.StateText = () => {
				string said = state?.Invoke();
				return said == null ? null : said + ", " + total.text;
			};
		}

		// ---- skip ----

		// A skip uses up a charge as a pick does, so a pick asked for and then cancelled at the
		// cornerstone limit is forgotten just before the press: OnPop must not say it was made.
		private void Skip(GraphBuilder b, AltarPanel panel) {
			b.Button(panel.skipButton, () => ControlLabels.Of(panel.skipButton) ?? Loc.T("economy.altar.skip"))
				.WithResult(() => _asked = null, _ => Loc.T("economy.altar.skipped"));
		}
	}
}
