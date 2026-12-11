using ATSAccessibility.UI.Tooltips.Renderers;
using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Model;
using Eremite.View.HUD;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// The HUD's fourth stop: the species living in the settlement. A first line of the
	/// settlement's totals, then a table with a row for each species slot the HUD shows. Right goes along the row, each cell saying what it is: resolve
	/// as V reads it, the villagers with free places in the species' own houses, the favouring
	/// switch, then a cell for each need with the numbers the species panel draws on its icon
	/// (<see cref="SpeciesNeeds"/>). Then a row of the needs two or more species share, those under
	/// the species' own needs. Space on a species reads
	/// its details, on a need the need's. Enter on a species lists where its
	/// villagers work (<see cref="WorkplacesScreen"/>).
	///
	/// The favouring switch is the one thing here the player changes, and the one exception to
	/// keeping changeable values out of tables, at the owner's wish: a toggle takes Enter, so
	/// Left and Right still move along the row. It is the favouring button of that species'
	/// panel. The button lives inside the panel, so when the panel is closed Enter opens it
	/// first, with the HUD's own button for that, and then clicks.
	///
	/// For a sighted onlooker, the panel of the species whose row has the focus is open
	/// (<see cref="FollowFocus"/>): the mod opens it on arriving at the row and closes it on leaving,
	/// for another row, another stop or the map. Every other species' panel is kept closed. Arriving
	/// at a species' row also plays that species' call, the game's sound for picking it.
	/// </summary>
	internal static class SpeciesStop {
		public const string Key = "species";

		// The row of the shared needs has no game object of its own.
		private static readonly object SharedRow = new object();

		// The cells every species' row has before its needs: resolve, villagers, favouring.
		private const int Fixed = 3;

		public static void Build(GraphBuilder b) {
			var hud = HudViews.Get<RacesHUD>();
			if (hud == null || !GraphBuilderControls.Shown(hud)) return;
			bool any = false;
			foreach (RacesHUDSlot slot in hud.slots)
				if (Present(slot)) { any = true; break; }
			if (!any) return;

			var slots = new List<RacesHUDSlot>();
			var races = new List<RaceModel>();
			foreach (RacesHUDSlot slot in hud.slots)
				if (Present(slot)) {
					slots.Add(slot);
					races.Add(slot.GetRaceModel());
				}
			var shared = SpeciesNeeds.Shared(races);

			// Every cell says what it is, so the columns have no headers: there are as many as the
			// longest row has cells.
			int width = Fixed + shared.Count;
			foreach (RaceModel race in races) width = Math.Max(width, Fixed + SpeciesNeeds.Of(race).Count);
			var sheet = new GraphSheet(b, "settlement:species:");
			sheet.Region(Loc.T("settlement.species.name"), new string[width]);
			// The totals the HUD shows over the species, first and on one line.
			var totals = HudViews.Get<RacesStatsHUD>();
			if (totals != null && GraphBuilderControls.Shown(totals))
				sheet.Line(GraphNodes.Text(() => Spoken.Join(Loc.T("settlement.species.all"), Villagers(null))));
			foreach (RacesHUDSlot slot in slots) {
				RaceModel race = slot.GetRaceModel();
				string name = race.Name;
				var cells = new List<NodeVtable> {
					GraphNodes.Text(() => Resolve(name)),
					GraphNodes.Text(() => Villagers(race)),
					Favoring(slot),
				};
				cells.AddRange(SpeciesNeeds.Cells(race));
				sheet.Row(Species(race), race, cells.ToArray());
			}
			// The needs that species share, lined up under the species' own needs.
			if (shared.Count > 0) {
				var cells = new NodeVtable[Fixed + shared.Count];
				for (int i = 0; i < shared.Count; i++) cells[Fixed + i] = SpeciesNeeds.SharedCell(shared[i].Key, shared[i].Value);
				sheet.Row(GraphNodes.Text(() => Loc.T("settlement.species.needs.shared")), SharedRow, cells);
			}
			sheet.Finish();
			b.SetRegion(null);
		}

		// A species the HUD shows a slot for: the game switches the slot on when the species is
		// revealed.
		private static bool Present(RacesHUDSlot slot) => GraphBuilderControls.Shown(slot) && slot.GetRaceModel() != null;

		// The row's first cell: the species, and what the row's other cells say in short, so that
		// moving down the first column reads each species whole.
		private static NodeVtable Species(RaceModel race) {
			string name = race.Name;
			var node = GraphNodes.Text(() => race.pluralName.Text);
			node.With(new NodeAnnouncement(() => Loc.T("settlement.species.row", new {
				resolve = GameMB.ResolveService.GetRoundedResolveFor(name),
				population = GameMB.VillagersService.GetRaceAmount(name),
				free = GameMB.VillagersService.GetDefaultProfessionAmount(name),
			})));
			node.With(new NodeAnnouncement(() => {
				int homeless = GameMB.VillagersService.GetHomelessAmount(name);
				return homeless > 0 ? Loc.T("settlement.species.row.homeless", new { homeless }) : null;
			}));
			// Leaving and favoured are the two states the slot marks with a picture. Live: either
			// starting while the player is on the row is spoken.
			node.With(new NodeAnnouncement(() => GameMB.VillagersService.GetRaceAmount(name) > 0 && GameMB.ResolveService.IsRaceLeaving(name)
				? Loc.T("settlement.species.leaving")
				: SpeciesText.WillLeave(name) ? Loc.T("settlement.species.will_leave") : null, live: true));
			node.With(new NodeAnnouncement(() => GameMB.ResolveService.IsFavored(name) ? Loc.T("settlement.species.favored") : null, live: true));
			node.OnDetails = Details.Of(race);
			// Enter: where the species' villagers work, to find one that went missing.
			node.OnActivate = () => WorkplacesScreen.Open(race);
			return node;
		}

		// Resolve as V says it: the resolve that gives reputation, and where resolve is heading.
		private static string Resolve(string name) {
			var resolve = GameMB.ResolveService;
			int current = resolve.GetRoundedResolveFor(name), target = resolve.GetTargetResolveFor(name);
			// The game writes a dash for the threshold while resolve gives no reputation.
			string line = GameMB.EffectsService.IsReputationFromResolveBlocked()
				? Loc.T("settlement.species.cell.resolve.unrewarded", new { resolve = current })
				: Loc.T("settlement.species.cell.resolve", new { resolve = current, threshold = resolve.GetMinResolveForReputation(name) });
			return Spoken.Join(line,
				target > current ? Loc.T("settlement.readout.species.rising", new { target })
					: target < current ? Loc.T("settlement.readout.species.falling", new { target }) : null);
		}

		// The species' villagers, or with no species all of them: how many, how many are free, how
		// many have no home, and the free places in houses, from the housing tooltip. A species'
		// row has its own houses; the totals have the shelters, which any species lives in. Free
		// places are left out at none: villagers move into any free place they can use, so while
		// some are homeless there are none, and the homeless already say so.
		private static string Villagers(RaceModel race) {
			var villagers = GameMB.VillagersService;
			string name = race?.Name;
			int homeless = name != null ? villagers.GetHomelessAmount(name) : villagers.GetHomelessAmount();
			return Spoken.Join(Loc.T("settlement.species.cell.villagers", new {
					population = name != null ? villagers.GetRaceAmount(name) : villagers.VillagerCount,
					free = name != null ? villagers.GetDefaultProfessionAmount(name) : villagers.GetDefaultProfessionAmount(),
				}),
				homeless > 0 ? Loc.T("settlement.species.row.homeless", new { homeless }) : null,
				Housing(race));
		}

		private static string Housing(RaceModel race) {
			var tooltip = MB.TooltipsService.Get<HousingHUDTooltip>();
			if (tooltip == null) return null;
			int ready = race != null ? tooltip.CalculateRacialHousingLeft(race, onlyFinished: true) : tooltip.CalculateBasicHousingLeft(onlyFinished: true);
			int all = race != null ? tooltip.CalculateRacialHousingLeft(race, onlyFinished: false) : tooltip.CalculateBasicHousingLeft(onlyFinished: false);
			string kind = race != null ? "housing" : "shelters";
			return Spoken.Join(
				ready > 0 ? Loc.T("settlement.species.cell." + kind, new { ready }) : null,
				all > ready ? Loc.T("settlement.species.cell." + kind + ".building", new { building = all - ready }) : null);
		}

		// The species' favouring switch, a cell of its row: the button of the species' panel. The
		// button's explanation is on Space only, to keep the cell short.
		private static NodeVtable Favoring(RacesHUDSlot slot) {
			FavoringButton favoring = slot.racePanel != null ? slot.racePanel.favoringButton : null;
			if (favoring == null) return null;
			RaceModel race = slot.GetRaceModel();
			var node = GraphNodes.Toggle(() => Loc.T("settlement.species.favoring"),
				() => GameMB.ResolveService.IsFavored(race.Name),
				null,
				// The button's own rule for being usable (its cooldown, a species that cannot be
				// favoured, too few species): it applies it to itself every frame while shown.
				() => favoring.ShouldBeInteractable(),
				announceOnActivate: false);
			node.OnActivate = () => Favor(slot, favoring); // also when disabled, to say "Unavailable"
			node.OnDetails = Details.OfText(() => favoring.GetTooltipHeader(), () => favoring.GetTooltipDesc());
			// After a change the game makes the player wait, and shows it only as a picture filling
			// up: the time left is said with the switch, and is the answer to Enter meanwhile.
			node.With(new NodeAnnouncement(FavorCooldown));
			// A refusal says why: what the button's tooltip says when the species cannot be
			// favoured at all, otherwise the wait, or that the species has no villagers.
			node.WithRefusal(() => FavorBlocked(favoring) ?? FavorCooldown()
				?? (favoring.HasAnyMembers() ? null : Loc.T("settlement.species.no_villagers")));
			// Type-ahead finds the row by its species, not every row by the switch's name.
			node.SearchText = null;
			return node;
		}

		// The button's tooltip, for the cases it explains: a species that cannot be favoured, too
		// few other species, favouring blocked. Null otherwise: its usual text is an explanation.
		private static string FavorBlocked(FavoringButton favoring)
			=> !favoring.CanBeFavored() || !favoring.EnoughRacesToEnable() || favoring.IsBlocked() ? favoring.GetTooltipDesc() : null;

		private static string FavorCooldown() {
			var resolve = GameMB.ResolveService;
			if (!resolve.IsFavoringOnCooldown()) return null;
			return Loc.T("settlement.species.favor_cooldown", new { time = TextUtil.StripRichText(MB.RichTextService.GetMinSecTimer(resolve.GetFavorCooldownLeft())) });
		}

		// ---- the panel follows the focus ----

		// The slot whose row had the focus when the panels were last set, and the HUD they were set
		// on: a new settlement's are set afresh, closing any its save left open.
		private static RacesHUDSlot _followed;
		private static RacesHUD _hud;

		/// <summary>Every frame the settlement is the focused screen: the panel of the species whose
		/// row has the focus is open and every other species' panel is closed, set each time the focus
		/// moves. A panel open with no sign of it would be no use to the player, who cannot see it.
		/// While another screen covers the settlement, the panels stay as they are.</summary>
		internal static void FollowFocus() {
			var hud = HudViews.Get<RacesHUD>();
			RacesHUDSlot focused = FocusedSlot(hud);
			if (focused == _followed && hud == _hud) return;
			bool landed = focused != null && hud == _hud;
			_followed = focused;
			_hud = hud;
			// Arriving at a species' row plays the species' own call, as picking it in the game's
			// species row does (RacesHUD.PlayPickSound).
			if (landed) Call(focused.GetRaceModel());
			// A tutorial opens and closes the panels itself, and keeps the player's hands off them.
			if (hud == null || MB.TutorialService.IsActive()) return;
			foreach (RacesHUDSlot slot in hud.slots) {
				RaceModel race = slot != null && slot.racePanel != null ? slot.GetRaceModel() : null;
				if (race == null) continue;
				bool open = GameMB.RacesService.IsPanelEnabledFor(race);
				if (slot == focused && !open) slot.ShowRacePanel();
				else if (slot != focused && open) slot.HideRacePanel();
			}
		}

		private static void Call(RaceModel race) {
			var call = race != null ? race.avatarClickSound : null;
			if (call == null) return;
			try {
				MB.SoundsManager.PlaySoundEffect(call.GetSound());
			} catch (Exception e) {
				Main.Log?.Log("[species] the call of " + race.Name + " did not play: " + e.Message);
			}
		}

		// The slot of the species whose row, any cell of it, has the focus; null anywhere else.
		private static RacesHUDSlot FocusedSlot(RacesHUD hud) {
			if (hud == null) return null;
			var navigator = Navigation.Active as GraphNavigator;
			if (navigator == null || !Equals(navigator.FocusedStop, Key)) return null;
			if (!(GraphSheet.RowOf(navigator.FocusedNodeId) is RaceModel race)) return null;
			foreach (RacesHUDSlot slot in hud.slots)
				if (slot != null && slot.GetRaceModel() == race) return slot;
			return null;
		}

		private static void Favor(RacesHUDSlot slot, FavoringButton favoring) {
			if (!favoring.ShouldBeInteractable()) {
				ControlNodes.Refuse();
				return;
			}
			if (GraphBuilderControls.Shown(favoring.button)) {
				ControlNodes.Click(favoring.button);
				return;
			}
			// The species' panel is closed: open it with the slot's own button, then click. During a
			// tutorial the game takes that click and opens nothing.
			if (!Press.Left(slot.panelButton) || !slot.racePanel.ActiveInHierarchy) {
				ControlNodes.Refuse();
				return;
			}
			HudPress.WhenShown(slot, () => favoring.button);
		}
	}
}
