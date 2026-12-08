using ATSAccessibility.UI.Controls;
using System.Collections.Generic;
using Eremite;
using Eremite.Controller;
using Eremite.Model;
using Eremite.Model.Meta;
using static ATSAccessibility.UI.Tooltips.Renderers.EffectLinks;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>The player's progress outside a settlement (citadel upgrades, deeds, the
	/// Queen's Hand Trial), which the meta services keep once a profile is loaded.</summary>
	internal static class MetaFacts {
		/// <summary>True once the meta services can be asked.</summary>
		public static bool Ready {
			get {
				var meta = MetaController.Instance;
				return meta != null && meta.MetaServices != null && meta.MetaServices.Loaded;
			}
		}

		/// <summary>True in the Queen's Hand Trial, where upgrades have other names and prices.</summary>
		public static bool Ironman => Ready && MB.IsIronman;
	}

	/// <summary>What the meta reward pages and the pages that list rewards share.</summary>
	internal static class MetaRewards {
		// "Rewards", the header of the game's own popup of meta rewards.
		private const string RewardsHeader = "GameUI_MetaRewardsPopup_Header";

		/// <summary>A reward as a line in a list of rewards: its name, with the amount in front
		/// where the reward is a number of something ("5 Food Stockpiles"), as the game's slot
		/// writes the amount over the icon.</summary>
		public static string Said(MetaRewardModel reward) {
			string name = Details.NameOf(reward);
			if (name == null) return null;
			switch (reward) {
				case CurrencyMetaRewardModel paid when paid.currency != null:
					return GameData.Amount(paid.currency.amount, name);
				// "50 Exp. Points": its name, Honor Badge, does not say what it is.
				case ExpMetaRewardModel _ when !GameData.IsMissing(reward.Description):
					return TextUtil.StripRichText(reward.Description);
				default:
					return name;
			}
		}

		/// <summary>One line a reward, each a link to the reward's own page. With <paramref name="full"/>
		/// also the reward's label and description, as the citadel upgrade's card has them.</summary>
		public static void Write(MetaRewardModel[] rewards, DetailsDoc doc, bool withHeading = false, bool full = false) {
			if (rewards == null) return;
			bool headed = !withHeading;
			foreach (var reward in rewards) {
				if (reward == null) continue;
				string said = Said(reward);
				if (said == null) continue;
				if (!headed) {
					doc.Heading(GameData.Text(RewardsHeader));
					headed = true;
				}
				if (!full) {
					doc.Line(Spoken.Join(said, Details.DoesOf(reward)), reward);
					continue;
				}
				doc.Line(reward.label != null ? Spoken.Join(said, reward.label.displayName.Text) : said, reward);
				doc.Text(EffectFacts.Try(() => reward.Description));
			}
		}

		/// <summary>The things a reward unlocks or gives, from the typed fields of the reward
		/// classes: a building, an effect, a good, a species, a trader. One case per class that
		/// holds such a field; a subclass with more to say comes before its base.</summary>
		public static List<object> Concerns(MetaRewardModel reward) {
			var things = new List<object>();
			switch (reward) {
				// Buildings.
				case BuildingMetaRewardModel r: Add(things, r.building); break;
				case EssentialRacialBuildingMetaRewardModel r: Add(things, r.building); Add(things, r.race); break;
				case EssentialBuildingMetaRewardModel r: Add(things, r.building); break;
				case HouseUpgradesUnlockMetaRewardModel r: AddAll(things, r.houses); break;

				// Effects.
				case EffectMetaRewardModel r: Add(things, r.effect); break;
				case EmbarkEffectMetaRewardModel r: Add(things, r.effect); break;

				// Goods. An embark bonus and a caravan good are an amount of the good.
				case EmbarkGoodMetaRewardModel r: AddAmount(things, r.good); break;
				case CaravanGoodMetaRewardModel r: AddAmount(things, r.good); break;
				case CurrencyMetaRewardModel r:
					if (r.currency != null && r.currency.currency != null) Add(things, r.currency.currency.good);
					break;

				// Species and traders.
				case RaceMetaRewardModel r: Add(things, r.race); break;
				case RevealEffectMetaRewardModel r:
					Add(things, r.race);
					if (r.race != null) Add(things, r.race.revealEffect);
					break;
				case TraderMetaRewardModel r: Add(things, r.trader); break;
			}
			return things;
		}

		// A good with its amount, so the line says how much.
		private static void AddAmount(List<object> things, GoodRef good) {
			if (good == null || good.good == null) return;
			things.Add(good.amount > 0 ? (object)good : good.good);
		}
	}

	/// <summary>
	/// A meta reward, from a <see cref="MetaRewardModel"/>: what a citadel upgrade, a deed or a
	/// new level gives. What the game's MetaRewardSlot, MetaRewardSimpleSlot and
	/// MetaRewardProgressionSlot show in the ModelTooltip (name, label, description) and the
	/// amount the slot writes over the icon, then the things the reward unlocks or gives, as
	/// links.
	/// </summary>
	public sealed class MetaRewardRenderer: DetailsRenderer<MetaRewardModel> {
		// "Amount", the game's own label for a number of something.
		private const string AmountLabel = "GameUI_TraderPanel_PickedAmount";

		protected override string Name(MetaRewardModel reward) => reward.DisplayName;

		// Not for a reward that is a thing the player knows by its name.
		public override string Does(object thing) {
			switch (thing) {
				case CurrencyMetaRewardModel _:
				case ExpMetaRewardModel _:
				case BuildingMetaRewardModel _:
				case EssentialBuildingMetaRewardModel _:
				case EmbarkGoodMetaRewardModel _:
				case EmbarkEffectMetaRewardModel _:
				case RaceMetaRewardModel _:
				case TraderMetaRewardModel _:
				case MenuSkinMetaRewardModel _:
				case CapitalHomeDecorationMetaRewardModel _:
					return null;
			}
			return EffectFacts.OneLine(EffectFacts.Try(() => ((MetaRewardModel)thing).Description));
		}

		protected override void Render(MetaRewardModel reward, DetailsDoc doc) {
			if (reward.label != null) doc.Line(reward.label.displayName.Text);
			// A reward that stands for a building, an effect or a species borrows its texts, and
			// some effects ask a settlement for their numbers.
			string description = EffectFacts.Try(() => reward.Description);
			doc.Text(description);

			var things = MetaRewards.Concerns(reward);
			// Goods named by icons in the description are linked from that line already.
			foreach (object named in TextLinks.In(description)) things.Remove(named);

			if (reward is CurrencyMetaRewardModel paid && paid.currency != null && paid.currency.currency != null) {
				// The amount is of the citadel resource: one line says both and opens the good.
				var good = paid.currency.currency.good;
				doc.Line(GameData.Amount(paid.currency.amount, paid.currency.DisplayName), good);
				things.Remove(good);
			} else if (!(reward is CaravanGoodMetaRewardModel)) {
				// A caravan good's amount is said with the good below.
				doc.Fact(GameData.Text(AmountLabel), EffectFacts.Try(reward.GetAmountText));
			}
			EffectFacts.Concerns(things, doc);
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	using Eremite.Model.Meta;

	public static partial class DetailsDev {
		/// <summary>The meta reward with this model name, or the first whose model name or
		/// display name contains the text.</summary>
		public static MetaRewardModel MetaReward(string name) =>
			FindEffectKind(GameData.Settings.metaRewards, name, reward => reward.DisplayName);

		/// <summary>The first meta reward of the class with this name
		/// ("BuildingMetaRewardModel"), or of a class whose name contains the text: one of each
		/// family without knowing a model's name. <paramref name="skip"/> passes over that many
		/// matches.</summary>
		public static MetaRewardModel MetaRewardOfType(string typeName, int skip = 0) {
			foreach (bool exact in new[] { true, false })
				foreach (var reward in GameData.Settings.metaRewards) {
					if (reward == null) continue;
					string type = reward.GetType().Name;
					if (exact ? type != typeName : !EffectKindContains(type, typeName)) continue;
					if (skip-- <= 0) return reward;
				}
			return null;
		}

		/// <summary>The classes of the game's meta rewards with how many models each has, one a
		/// line, to pick names for <see cref="MetaRewardOfType"/>.</summary>
		public static string MetaRewardTypes() {
			var counts = new System.Collections.Generic.SortedDictionary<string, int>();
			foreach (var reward in GameData.Settings.metaRewards) {
				if (reward == null) continue;
				string type = reward.GetType().Name;
				counts[type] = counts.TryGetValue(type, out int count) ? count + 1 : 1;
			}
			var text = new System.Text.StringBuilder();
			foreach (var entry in counts) text.Append(entry.Key).Append("  ").Append(entry.Value).Append('\n');
			return text.ToString();
		}
	}
}
#endif
