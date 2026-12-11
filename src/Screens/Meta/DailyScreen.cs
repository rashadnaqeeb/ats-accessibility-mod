using System.Linq;
using ATSAccessibility.Screens.WorldMap;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.WorldMap.UI;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// The daily expedition (the game's DailyChallengePopup). Tab stops: the
	/// currencies, the challenge, where focus starts (its text,
	/// time left, biome, species), the difficulty with what it changes, the modifiers, what the
	/// expedition starts with, the rewards, then Embark. Everything but the difficulty
	/// is fixed for the day.
	/// </summary>
	public sealed class DailyScreen: PopupScreen<DailyChallengePopup> {
		public DailyScreen() : base(titleKey: "meta.daily.title", close: p => p.closeButton) { }

		// Never the popup's own header text: the game leaves that one in English in other languages.
		// The base class takes a popup's header where it has one, so the title is given here.
		protected override string Title(DailyChallengePopup popup) => Loc.T("meta.daily.title");

		public override object InitialFocusStop => "challenge";

		protected override void Build(GraphBuilder b, DailyChallengePopup popup) {
			MetaParts.Owned(b);
			b.BeginStop("challenge");
			b.Text(popup.descText);
			b.Text(popup.timeLeft);
			b.Line(popup.biomeText, () => Loc.T("meta.biome_is", new { name = popup.biomeText.text }))
				.WithDetails(Details.OfText(() => popup.GetBiome().displayName.Text, () => popup.GetBiome().description.Text))
				.WithLook(popup.GetBiome);
			// The slots hold only a picture, so the species come from the challenge they were filled from.
			// A challenge may name fewer than a settlement has; the game shows question marks for the rest.
			var species = popup.challange.initialVillagers.Distinct().ToList();
			foreach (string name in species) {
				var race = MB.Settings.GetRace(name);
				b.Line("daily:race:" + name, () => race.displayName.Text).WithDetails(Details.Of(race));
			}
			if (species.Count < MB.Settings.gameplayRaces)
				b.Line("daily:race:unknown", () => Loc.T("meta.daily.unknown_species", new { count = MB.Settings.gameplayRaces - species.Count }));

			b.BeginStop("difficulty");
			var picker = popup.difficultyPicker;
			b.Difficulty(picker, () => Loc.T("meta.difficulty"));
			b.Line("daily:mysteries", () => Loc.T("meta.mysteries_count", new {
				positive = popup.difficulty.positiveEffects,
				negative = popup.difficulty.negativeEffects,
			}));
			b.Text(popup.magnitudeText);

			b.BeginStop("modifiers").PushContext(Loc.T("meta.history.modifiers"), Loc.T("common.role.list"));
			foreach (var slot in popup.modifiersSlots) b.Effect(slot).WithValue(() => MetaParts.Polarity(slot.model.IsPositive));
			b.PopContext();

			b.BeginStop("embark").PushContext(Loc.T("meta.embark_goods"), Loc.T("common.role.list"));
			foreach (var slot in popup.embarkGoodsSlots) b.Good(slot);
			foreach (var slot in popup.embarkBonusesSlots) b.Effect(slot);
			b.PopContext();

			b.BeginStop("rewards").PushContext(Loc.T("meta.rewards.title"), Loc.T("common.role.list"));
			if (popup.completedMarker.activeSelf) b.Line("daily:completed", () => Loc.T("meta.daily.completed"));
			foreach (var slot in popup.metaCurrenciesSlots) b.Currency(slot);
			b.Text(popup.expCounter);
			b.PopContext();

			b.BeginStop("buttons");
			b.Button(popup.embarkButton);
		}
	}
}
