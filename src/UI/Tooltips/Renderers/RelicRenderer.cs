using System.Collections.Generic;
using Eremite;
using Eremite.Model.Orders;
using Eremite.Buildings;
using Eremite.Model;
using Eremite.Model.Effects;
using UnityEngine;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>A glade event's encyclopedia page for one entry of its
	/// <see cref="RelicModel.difficulties"/>: what the game's preview shows with that entry picked
	/// in its difficulty dropdown.</summary>
	public sealed class RelicAtDifficulty {
		public readonly RelicModel Relic;
		/// <summary>The place in <see cref="RelicModel.difficulties"/>, from 0.</summary>
		public readonly int Index;

		public RelicAtDifficulty(RelicModel relic, int index) {
			Relic = relic;
			Index = index;
		}
	}

	/// <summary>
	/// A glade event as the encyclopedia shows it (the game's RelicPreview and its panels), from a
	/// <see cref="RelicModel"/>: category, danger, description, size, moving, workplaces, the
	/// threats while it stands unsolved, then each decision with its time, goods, working effects
	/// and possible rewards. The game's preview has a difficulty dropdown; this page shows the
	/// difficulty of the running settlement, or outside one the difficulty last picked, as the
	/// preview opens, and links the others: each is a <see cref="RelicAtDifficulty"/>, the same
	/// page for that difficulty.
	/// </summary>
	public sealed class RelicModelRenderer: DetailsRenderer {
		public override bool Handles(object thing) => thing is RelicModel || thing is RelicAtDifficulty;

		// The model and the entry of its difficulties the page is for: the one asked for, or the
		// one the preview opens on.
		private static RelicModel Model(object thing, out RelicDifficulty difficulty) {
			difficulty = null;
			var model = thing as RelicModel;
			if (thing is RelicAtDifficulty at) {
				model = at.Relic;
				var all = model != null ? model.difficulties : null;
				if (all != null && at.Index >= 0 && at.Index < all.Length) difficulty = all[at.Index];
			}
			if (model != null && difficulty == null)
				difficulty = RelicText.DifficultyFor(model, RelicText.PreferredDifficulty());
			return model;
		}

		public override string Name(object thing) {
			var model = Model(thing, out RelicDifficulty difficulty);
			if (model == null) return null;
			string name = model.displayName.Text;
			// One of several pages of the same event: said with its difficulty.
			string level = thing is RelicAtDifficulty ? RelicText.DifficultyName(difficulty) : null;
			return string.IsNullOrEmpty(level)
				? name
				: Loc.T("tooltips.relic.at_difficulty", new { relic = name, difficulty = level });
		}

		public override void Render(object thing, DetailsDoc doc) {
			var model = Model(thing, out RelicDifficulty difficulty);
			if (model == null) return;
			RelicText.Identity(model, doc);
			RelicText.DifficultyLine(model, difficulty, doc);
			OtherDifficulties(model, difficulty, doc);
			BuildingRenderer.SizeAndMoving(model, null, doc);
			if (model.workplaces != null && model.workplaces.Length > 0)
				doc.Fact(Loc.T("tooltips.workplaces"), model.workplaces.Length.ToString());
			BuildingRenderer.Specializations(model, null, doc);

			Threats(model, difficulty, doc);

			var decisions = difficulty?.decisions;
			// The preview shows an event with a choice in its decision panel, one slot a decision,
			// and any other in its requirements panel, which the model may hide.
			bool choice = decisions != null && decisions.Length > 1;
			int rewardSets = !model.hasDynamicRewards && model.decisionsRewards != null ? model.decisionsRewards.Length : 0;
			int count = Mathf.Max(decisions != null ? decisions.Length : 0, rewardSets);
			for (int i = 0; i < count; i++) {
				var decision = RelicText.DecisionAt(decisions, i);
				string label = RelicText.DecisionLabel(decision, i);
				bool own = decisions != null && i < decisions.Length;
				bool requirements = own && (choice || !model.hideRequirementsPanel);
				if (count > 1) doc.Heading(label);
				else if (requirements && RelicText.HasRequirements(model, decision))
					doc.Heading(GameData.Text("GameUI_RelicPanel_RequirementsHeader"));
				// The tooltip of the decision's slot.
				if (own && choice && decision.decisionTag != null)
					doc.Line(GameData.Text("DecisionTag_Generic_Desc", decision.decisionTag.displayName.Text));
				if (requirements) Requirements(model, decision, doc);
				if (i < rewardSets && model.decisionsRewards[i] != null) {
					// The whole table the game draws the rewards from: the heading says so, or
					// the list reads as if every one were given.
					doc.Heading(Loc.T("tooltips.relic.possible_rewards", new { header = RelicText.RewardsHeader(decision, count > 1) }));
					foreach (EffectModel reward in model.decisionsRewards[i].GetAllEffects())
						RelicText.Effect(doc, reward);
				}
			}

			if (model.hasDynamicRewards) RewardTiers(model, doc);
		}

		// The rest of the game's RelicPreviewDifficultyPicker: every other entry of the model's
		// difficulties by its name, each opening the page for it.
		private static void OtherDifficulties(RelicModel model, RelicDifficulty shown, DetailsDoc doc) {
			var all = model.difficulties;
			if (shown == null || all == null || all.Length < 2) return;
			var others = new List<RelicAtDifficulty>();
			for (int i = 0; i < all.Length; i++)
				if (all[i] != null && all[i] != shown) others.Add(new RelicAtDifficulty(model, i));
			doc.List(Loc.T("tooltips.relic.other_difficulties"), others, other => RelicText.DifficultyName(all[other.Index]));
		}

		// The game's RelicPreviewEffectsPanel: the fixed threats, or each tier with its time.
		private static void Threats(RelicModel model, RelicDifficulty difficulty, DetailsDoc doc) {
			bool any = false;
			void Head() {
				if (!any) doc.Heading(GameData.Text("GameUI_RelicPanel_ActiveEffectsHeader"));
				any = true;
			}
			if (!model.hasDynamicEffects) {
				if (model.activeEffects != null)
					foreach (EffectModel effect in model.activeEffects) {
						if (effect == null) continue;
						Head();
						RelicText.Effect(doc, effect);
					}
			} else if (model.effectsTiers != null) {
				float ratio = difficulty != null ? difficulty.effectTimeToStartRatio : 1f;
				foreach (EffectStep tier in model.effectsTiers) {
					if (tier == null || tier.effect == null) continue;
					foreach (EffectModel effect in tier.effect) {
						if (effect == null) continue;
						Head();
						RelicText.EffectAfter(doc, tier.timeToStart * ratio, effect);
					}
				}
				if (any && model.isContinuous) doc.Line(Loc.T("tooltips.relic.repeats"));
			}
			if (any && model.areEffectsPermanent) doc.Text(GameData.Text("Effect_PermanentEffectAddon"));
		}

		// The game's RelicPreviewRequirementsPanel and RelicPreviewDecisionSlot.
		private static void Requirements(RelicModel model, RelicDecision decision, DetailsDoc doc) {
			if (decision.workingTime > 0f)
				doc.Line(GameData.Text("GameUI_RelicPanel_Requirements_TimeHeader", GameData.MinSec(decision.workingTime)));
			foreach (GoodsSet set in RelicText.Sets(decision)) RelicText.Needs(doc, set);
			RelicText.WorkingEffects(doc, decision);
			if (model.hasOrder && model.orderModel != null)
				RelicText.Request(doc, model.orderModel, model.orderModel, 0, null);
		}

		private static void RewardTiers(RelicModel model, DetailsDoc doc) {
			if (model.rewardsTiers == null) return;
			bool any = false;
			foreach (RewardStep tier in model.rewardsTiers) {
				if (tier == null) continue;
				var rewards = new List<EffectModel>();
				if (tier.rewards != null) rewards.AddRange(tier.rewards);
				if (tier.rewardsTable != null) rewards.AddRange(tier.rewardsTable.GetAllEffects());
				foreach (EffectModel reward in rewards) {
					if (reward == null) continue;
					if (!any) doc.Heading(GameData.Text("GameUI_RelicPanel_RewardsHeader"));
					any = true;
					RelicText.EffectAfter(doc, tier.timeToStart, reward);
				}
			}
		}
	}

	/// <summary>
	/// A glade event standing in the settlement, from the live <see cref="Relic"/>: what the
	/// game's RelicPanel shows. The same identity lines as the model, then the state of the
	/// investigation, progress and time left, the threats active now and the next tier with its
	/// time, each decision with goods delivered or in storage and the rewards rolled for it, and
	/// after solving the goods waiting to be carried away. Reading only: choosing and starting
	/// belong to the building panel's screen.
	/// </summary>
	public sealed class RelicRenderer: DetailsRenderer<Relic> {
		protected override string Name(Relic relic) => relic.model != null ? relic.model.displayName.Text : null;

		protected override void Render(Relic relic, DetailsDoc doc) => Write(relic, doc, quick: false);

		// Where the event stands and what it threatens. The decisions are for the page and the panel.
		public override void Quick(object thing, DetailsDoc doc) {
			var relic = (Relic)thing;
			if (!GameData.InSettlement) {
				Render(relic, doc);
				return;
			}
			Write(relic, doc, quick: true);
			if (relic.model != null) doc.EndSection().Text(relic.model.Description);
		}

		private static void Write(Relic relic, DetailsDoc doc, bool quick) {
			var model = relic.model;
			var state = relic.state;
			if (model == null || state == null) return;
			if (!quick) RelicText.Identity(model, doc);
			if (!GameData.InSettlement) return;

			var difficulty = relic.Difficulty ?? RelicText.DifficultyFor(model, GameMB.BiomeService.DifficultyIndex);
			if (!quick) RelicText.DifficultyLine(model, difficulty, doc);
			var decisions = difficulty?.decisions;
			bool hasDecisions = decisions != null && decisions.Length > 0;
			bool started = state.investigationStarted;
			bool finished = state.investigationFinished;
			bool built = relic.IsFinished();

			if (finished) doc.Line(Loc.T("tooltips.relic.finished"));
			else if (started) doc.Line(Loc.T("tooltips.relic.started"));
			else doc.Line(Loc.T("tooltips.relic.not_started"));
			if (!quick && model.workplaces != null && model.workplaces.Length > 0)
				doc.Line(Loc.T("tooltips.relic.workers", new { count = relic.CountWorkers(), total = model.workplaces.Length }));
			if (!quick) BuildingRenderer.Specializations(model, relic, doc);

			int rewardSets = !model.hasDynamicRewards && state.rewardsSets != null ? state.rewardsSets.Length : 0;
			int count = Mathf.Max(hasDecisions ? decisions.Length : 0, rewardSets);

			if (finished) {
				if (count > 1 && state.decisionIndex >= 0)
					doc.Fact(Loc.T("tooltips.relic.decision"),
						RelicText.DecisionLabel(RelicText.DecisionAt(decisions, state.decisionIndex), state.decisionIndex));
				Awaiting(state, doc);
				return;
			}

			// The game's RelicProgressPanel: the bar and the time line. The time is the game's own
			// estimate, which counts the workers assigned.
			if (hasDecisions && relic.HasWorkingTime()) {
				if (started)
					doc.Fact(Loc.T("tooltips.relic.progress"), MB.TextsService.GetPercentage(state.workProgress.RoundToPerc()));
				doc.Line(GameData.Text("GameUI_RelicPanel_Requirements_TimeHeader",
					GameData.MinSec(relic.GetExpectedWorkingTimeLeft())));
			}

			if (built) {
				Threats(relic, doc);
				Blast.Write(relic, doc);
			}
			if (quick) return;

			int chosen = relic.GetSafeDecisionIndex();
			for (int i = 0; i < count; i++) {
				// Once started the choice is locked: only the chosen decision is left to read.
				if (started && i != chosen) continue;
				var decision = RelicText.DecisionAt(decisions, i);
				string label = RelicText.DecisionLabel(decision, i);
				bool own = hasDecisions && i < decisions.Length;
				bool requirements = own && !model.hideRequirementsPanel;
				if (count > 1)
					doc.Heading(state.decisionIndex == i ? Loc.T("tooltips.relic.chosen", new { decision = label }) : label);
				else if (requirements && RelicText.HasRequirements(model, decision))
					doc.Heading(GameData.Text("GameUI_RelicPanel_RequirementsHeader"));
				// The tooltip of the decision's tag.
				if (hasDecisions && decisions.Length > 1 && own && decision.decisionTag != null)
					doc.Line(GameData.Text("DecisionTag_Generic_Desc", decision.decisionTag.displayName.Text));
				if (requirements) Requirements(relic, decision, i, doc);
				if (built && i < rewardSets && state.rewardsSets[i] != null) {
					doc.Heading(RelicText.RewardsHeader(decision, count > 1));
					foreach (string reward in state.rewardsSets[i])
						RelicText.Effect(doc, GameMB.GameModelService.GetEffect(reward));
				}
			}

			if (built && model.hasDynamicRewards) RewardTiers(relic, doc);
		}

		// The game's RelicEffectsPanel and RelicDynamicEffectsPanel.
		private static void Threats(Relic relic, DetailsDoc doc) {
			var model = relic.model;
			var state = relic.state;
			int before = doc.Lines.Count;
			doc.Heading(GameData.Text("GameUI_RelicPanel_ActiveEffectsHeader"));
			int headed = doc.Lines.Count;
			if (!model.hasDynamicEffects) {
				Effects(doc, model.activeEffects);
			} else if (model.effectsTiers != null && model.effectsTiers.Length > 0) {
				var tiers = model.effectsTiers;
				int current = state.currentDynamicEffect;
				if (current >= tiers.Length - 1) {
					Effects(doc, tiers[tiers.Length - 1].effect);
				} else {
					// A continuous event stays one step back and repeats its last tier.
					int from = state.continuousTicks > 0 ? current + 1 : current;
					if (from >= 0) Effects(doc, tiers[from].effect);
					float wait = Mathf.Max(0f, state.nextDynamicEffectChange - GameMB.GameTime);
					if (current + 1 >= 0 && tiers[current + 1].effect != null)
						foreach (EffectModel effect in tiers[current + 1].effect)
							RelicText.EffectIn(doc, wait, effect);
				}
			}
			if (doc.Lines.Count == headed) {
				// No threat to list: take the heading back.
				while (doc.Lines.Count > before) doc.Lines.RemoveAt(doc.Lines.Count - 1);
				return;
			}
			if (model.areEffectsPermanent) doc.Text(GameData.Text("Effect_PermanentEffectAddon"));
		}

		private static void Effects(DetailsDoc doc, EffectModel[] effects) {
			if (effects == null) return;
			foreach (EffectModel effect in effects) RelicText.Effect(doc, effect);
		}

		// The game's RelicDecisionSlot and RelicProgressPanel: a goods slot shows the picked good
		// and its amount before the start, delivered of required after it.
		private static void Requirements(Relic relic, RelicDecision decision, int decisionIndex, DetailsDoc doc) {
			var state = relic.state;
			var sets = RelicText.Sets(decision);
			for (int s = 0; s < sets.Length; s++) {
				GoodsSet set = sets[s];
				if (set == null || set.goods == null || set.goods.Length == 0) continue;
				GoodRef picked = set.goods[Mathf.Clamp(PickedIndex(state, decisionIndex, s), 0, set.goods.Length - 1)];
				if (picked == null || picked.good == null) continue;
				int stored = GameMB.StorageService.GetAmount(picked.Name);
				if (state.investigationStarted) {
					int delivered = state.relicGoods != null ? state.relicGoods.GetAmount(picked.Name) : 0;
					doc.Line(Loc.T("tooltips.relic.delivered", new {
						good = picked.DisplayName, delivered, required = picked.amount, stored }), picked.good);
				} else if (set.goods.Length > 1) {
					RelicText.Needs(doc, set);
					doc.Line(Loc.T("tooltips.relic.selected", new { good = Details.NameOf(picked), stored }), picked);
				} else {
					doc.Line(Loc.T("tooltips.relic.needs_stored", new { good = Details.NameOf(picked), stored }), picked);
				}
			}
			RelicText.WorkingEffects(doc, decision);
			var model = relic.model;
			if (model.hasOrder && model.orderModel != null)
				RelicText.Request(doc, model.orderModel, state.order != null ? (object)state.order : model.orderModel,
					state.order != null ? state.order.setIndex : 0, state.order?.objectives);
		}

		private static int PickedIndex(RelicState state, int decisionIndex, int setIndex) {
			var picked = state.pickedGoods;
			if (picked == null || decisionIndex < 0 || decisionIndex >= picked.Length) return 0;
			var row = picked[decisionIndex];
			return row != null && setIndex < row.Length ? row[setIndex] : 0;
		}

		// The game's RelicRewardsPanel for dynamic rewards: the last tier once reached, otherwise
		// the tier held now and the next one with its timer.
		private static void RewardTiers(Relic relic, DetailsDoc doc) {
			var state = relic.state;
			var tiers = state.rewardsTiers;
			if (tiers == null || tiers.Length == 0) return;
			doc.Heading(GameData.Text("GameUI_RelicPanel_RewardsHeader"));
			int current = state.currentDynamicReward;
			if (current >= tiers.Length - 1) {
				Rewards(doc, tiers[tiers.Length - 1]);
				return;
			}
			if (current >= 0) Rewards(doc, tiers[current]);
			float wait = Mathf.Max(0f, state.nextDynamicRewardChange - GameMB.GameTime);
			if (current + 1 >= 0 && tiers[current + 1] != null)
				foreach (string reward in tiers[current + 1])
					RelicText.EffectIn(doc, wait, GameMB.GameModelService.GetEffect(reward));
		}

		private static void Rewards(DetailsDoc doc, List<string> names) {
			if (names == null) return;
			foreach (string name in names) RelicText.Effect(doc, GameMB.GameModelService.GetEffect(name));
		}

		// The game's RelicStoragePanel: reward goods the scouts have not carried away yet.
		private static void Awaiting(RelicState state, DetailsDoc doc) {
			if (state.rewards == null || state.rewards.goods == null) return;
			foreach (var entry in state.rewards.goods) {
				if (entry.Value <= 0) continue;
				var good = new Good(entry.Key, entry.Value);
				doc.Line(Loc.T("tooltips.relic.awaiting", new { good = Details.NameOf(good) }), good);
			}
		}
	}

	/// <summary>The lines the glade event's two pages share, and the names of effects for any
	/// page that lists them.</summary>
	internal static class RelicText {
		/// <summary>Category, label, danger and description: the head of the game's preview.</summary>
		internal static void Identity(RelicModel model, DetailsDoc doc) {
			if (model.category != null) doc.Line(model.category.displayName.Text);
			// The game writes this label in capitals ("THREAT"), which a synthesizer may spell out.
			if (model.label != null) doc.Line(GameData.Calm(model.label.displayName.Text));
			doc.Fact(Loc.T("tooltips.danger"), GameData.Danger(model.dangerLevel));
			doc.Text(model.Description);
		}

		/// <summary>The difficulty the encyclopedia would open on: the settlement's, or the one
		/// last picked on the world map.</summary>
		internal static int PreferredDifficulty() {
			if (GameData.InSettlement) return GameMB.BiomeService.DifficultyIndex;
			if (MB.MetaController == null || MB.MetaServices == null) return 0;
			var gameplay = MB.MetaStateService?.Gameplay;
			return gameplay != null ? gameplay.lastPickedDifficlty : 0;
		}

		/// <summary>The model's entry for a difficulty, as <see cref="RelicModel.GetDifficulty"/>
		/// picks it, but never throwing: null when the model has none, and the nearest entry
		/// below when none matches.</summary>
		internal static RelicDifficulty DifficultyFor(RelicModel model, int index) {
			var all = model.difficulties;
			if (all == null || all.Length == 0) return null;
			RelicDifficulty found = all[0];
			foreach (RelicDifficulty entry in all)
				if (entry != null && entry.difficulty <= index) found = entry;
			return found;
		}

		/// <summary>The difficulty's name, as the preview's dropdown writes it. Nothing for an
		/// event that is the same on every difficulty.</summary>
		internal static void DifficultyLine(RelicModel model, RelicDifficulty difficulty, DetailsDoc doc) {
			if (difficulty == null || model.difficulties.Length < 2) return;
			doc.Fact(GameData.Text("WorldUI_FieldPanel_Difficulty"), DifficultyName(difficulty));
		}

		/// <summary>The name of the game difficulty an entry of a model's difficulties is for.
		/// Null when the game has no such difficulty to pick.</summary>
		internal static string DifficultyName(RelicDifficulty difficulty) {
			var all = GameData.Settings?.difficulties;
			if (difficulty == null || all == null) return null;
			foreach (DifficultyModel entry in all)
				if (entry != null && entry.canBePicked && entry.index == difficulty.difficulty)
					return entry.GetRawDisplayName();
			return null;
		}

		/// <summary>The decision at an index, clamped as <see cref="RelicModel.GetDecisionFor"/>
		/// clamps it: a reward set past the last decision belongs to the last one.</summary>
		internal static RelicDecision DecisionAt(RelicDecision[] decisions, int index) {
			if (decisions == null || decisions.Length == 0) return null;
			return decisions[Mathf.Clamp(index, 0, decisions.Length - 1)];
		}

		/// <summary>The decision's label and its tag, as <see cref="Relic.GetDecisionLabel"/>
		/// writes them. The tag is an icon there; spoken it is its name, in brackets so it does
		/// not run into the label ("Burn Down (Loyalty)"). A decision with neither is
		/// numbered.</summary>
		internal static string DecisionLabel(RelicDecision decision, int index) {
			string label = null;
			if (decision != null) {
				label = decision.label != null ? decision.label.displayName.Text : "";
				if (decision.decisionTag != null) label += " (" + decision.decisionTag.GetTextIcon() + ")";
			}
			return string.IsNullOrWhiteSpace(TextUtil.StripRichText(label))
				? Loc.T("tooltips.relic.decision_number", new { number = index + 1 })
				: label;
		}

		/// <summary>"Label - Rewards" over a decision's rewards, as the preview heads them, or
		/// plain "Rewards".</summary>
		internal static string RewardsHeader(RelicDecision decision, bool many) {
			if (many && decision != null && decision.label != null)
				return GameData.Text("GameUI_RelicPreview_DecisionRewards", decision.label.displayName.Text);
			return GameData.Text("GameUI_RelicPanel_RewardsHeader");
		}

		internal static GoodsSet[] Sets(RelicDecision decision) {
			if (decision == null || decision.requriedGoods == null || decision.requriedGoods.sets == null)
				return new GoodsSet[0];
			return decision.requriedGoods.sets;
		}

		internal static bool HasRequirements(RelicModel model, RelicDecision decision) {
			if (decision == null) return false;
			return decision.workingTime > 0f || Sets(decision).Length > 0
				|| (decision.workingEffects != null && decision.workingEffects.Length > 0)
				|| (model.hasOrder && model.orderModel != null);
		}

		/// <summary>One goods slot: the good it takes, or the goods it takes one of.</summary>
		internal static void Needs(DetailsDoc doc, GoodsSet set) {
			if (set == null || set.goods == null) return;
			int count = 0;
			foreach (GoodRef good in set.goods)
				if (good != null && good.good != null) count++;
			doc.List(set.goods, goods => Loc.T(count > 1 ? "tooltips.relic.needs_one_of" : "tooltips.relic.needs", new { goods }));
		}

		internal static void WorkingEffects(DetailsDoc doc, RelicDecision decision) {
			if (decision == null || decision.workingEffects == null) return;
			foreach (EffectModel effect in decision.workingEffects) {
				if (effect == null) continue;
				doc.Fact(GameData.Text("GameUI_RelicPanel_Requirements_EffectsHeader"), EffectName(effect), EffectLinks(effect));
			}
		}

		/// <summary>The order an event asks for, with its objectives as the event's card lists them.</summary>
		internal static void Request(DetailsDoc doc, OrderModel order, object thing, int setIndex, ObjectiveState[] states) {
			string header = GameData.Text("GameUI_RelicPanel_Requirements_OrdersHeader");
			string name = order.displayName.Text;
			if (GameData.IsMissing(TextUtil.StripRichText(name))) doc.Heading(header);
			else doc.Fact(header, name, thing);
			OrderRenderer.WriteObjectives(doc, OrderRenderer.Logics(order, setIndex), states);
		}

		/// <summary>A line that is an effect, linked to it.</summary>
		internal static void Effect(DetailsDoc doc, EffectModel effect) {
			if (effect == null) return;
			doc.Line(EffectName(effect), EffectLinks(effect));
		}

		/// <summary>An effect that starts a while after the step before it.</summary>
		internal static void EffectAfter(DetailsDoc doc, float seconds, EffectModel effect) {
			if (effect == null) return;
			if (seconds <= 0f) Effect(doc, effect);
			else doc.Line(Loc.T("tooltips.relic.after", new { time = GameData.MinSec(seconds), effect = EffectName(effect) }),
				EffectLinks(effect));
		}

		/// <summary>An effect that starts when a running timer ends.</summary>
		internal static void EffectIn(DetailsDoc doc, float seconds, EffectModel effect) {
			if (effect == null) return;
			doc.Line(Loc.T("tooltips.relic.next", new { time = GameData.MinSec(seconds), effect = EffectName(effect) }),
				EffectLinks(effect));
		}

		/// <summary>What an effect is called on a line: its name and the amount written on its icon,
		/// or for goods the amount and the good, which is what the game's slot shows.</summary>
		internal static string EffectName(EffectModel effect) {
			string name = effect.DisplayName;
			return string.IsNullOrWhiteSpace(TextUtil.StripRichText(name)) ? effect.Description : OrderRenderer.FullLine(effect);
		}

		// One link per line, to what the line says: the good where the line is "15 Amber", the
		// effect otherwise.
		internal static object[] EffectLinks(EffectModel effect) {
			if (effect is GoodsEffectModel goods && goods.good != null && goods.good.good != null)
				return new object[] { goods.good.good };
			return new object[] { effect };
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	public static partial class DetailsDev {
		/// <summary>The glade event model with this asset name ("Fuming Machinery"), or the first
		/// whose asset name or display name contains the text, ignoring case.</summary>
		public static RelicModel Relic(string name) {
			var relics = GameData.Settings.Relics;
			foreach (var relic in relics)
				if (relic.Name == name) return relic;
			foreach (var relic in relics)
				if (relic.Name.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0
					|| relic.displayName.Text.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0) return relic;
			return null;
		}

		/// <summary>The page of the glade event <see cref="Relic"/> finds for one entry of its
		/// difficulties, by the entry's place from 0: what a link of the model page's other
		/// difficulties opens. Null when there is no such event or entry.</summary>
		public static Renderers.RelicAtDifficulty RelicAt(string name, int difficulty) {
			var relic = Relic(name);
			if (relic == null || relic.difficulties == null) return null;
			return difficulty >= 0 && difficulty < relic.difficulties.Length
				? new Renderers.RelicAtDifficulty(relic, difficulty)
				: null;
		}

		/// <summary>The glade event standing in the settlement at this place in the game's list,
		/// from 0. Null past the end.</summary>
		public static Eremite.Buildings.Relic LiveRelic(int index) {
			foreach (var relic in GameMB.BuildingsService.Relics.Values)
				if (index-- == 0) return relic;
			return null;
		}

		/// <summary>The glade events standing in the settlement, one per line with the index
		/// <see cref="LiveRelic"/> takes.</summary>
		public static string LiveRelics() {
			var text = new System.Text.StringBuilder();
			int index = 0;
			foreach (var relic in GameMB.BuildingsService.Relics.Values)
				text.Append(index++).Append(": ").Append(relic.model.Name).Append('\n');
			return text.Length > 0 ? text.ToString() : "(none)";
		}
	}
}
#endif
