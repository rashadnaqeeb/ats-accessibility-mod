using System;
using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Model;
using Eremite.Model.Orders;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// One objective of an order as a thing with details: the game's <see cref="OrderLogic"/> and,
	/// for an order that is running, the <see cref="ObjectiveState"/> that holds its progress.
	/// Both are the game's live objects; nothing is copied.
	/// </summary>
	public sealed class OrderObjective {
		public readonly OrderLogic Logic;
		/// <summary>Null for an objective nobody has started: an option in the order pick, an
		/// order read from its model.</summary>
		public readonly ObjectiveState State;

		public OrderObjective(OrderLogic logic, ObjectiveState state = null) {
			Logic = logic;
			State = state;
		}

		public override bool Equals(object other) =>
			other is OrderObjective objective
			&& ReferenceEquals(objective.Logic, Logic) && ReferenceEquals(objective.State, State);

		public override int GetHashCode() => Logic == null ? 0 : Logic.GetHashCode();
	}

	/// <summary>
	/// An order: an <see cref="OrderModel"/> (every objectives set and the rewards it can give),
	/// an <see cref="OrderState"/> (a slot of the orders popup: locked, waiting for a pick,
	/// running, completed or failed) or an <see cref="OrderPickState"/> (one option of the order
	/// pick). What the game's OrderSlot and OrderPickSlot show: objectives, time, status,
	/// rewards. Each objective opens its own page.
	/// </summary>
	public sealed class OrderRenderer: DetailsRenderer {
		private const string Rewards = "GameUI_Orders_Rewards";
		private const string Failed = "GameUI_Orders_Failed";
		private const string Completed = "GameUI_Orders_CompletedLower";
		private const string Locked = "GameUI_OrdersPopup_Locked";
		private const string UnlocksIn = "GameUI_Orders_TimerHeader";
		private const string ChooseAnOrder = "GameUI_Orders_PickHeader";
		private const string FinishPreviousPick = "GameUI_Orders_PickHeader_Locked";
		private const string Ethereal = "GameUI_OrdersPopup_EtherealTooltip_Desc";
		private const string Tracked = "Label_DeedsTracked";
		// The orders popup writes the time on the deliver button ("Deliver (02:30)"); this is the
		// game's own "Time left: 02:30".
		private const string TimeLeft = "Effect_RemovalStatePreview_Generic_TimeLeft";

		public override bool Handles(object thing) =>
			thing is OrderModel || thing is OrderState || thing is OrderPickState;

		private static OrderModel Model(object thing) {
			switch (thing) {
				case OrderModel model: return model;
				case OrderState state: return ByName(state.model);
				case OrderPickState pick: return ByName(pick.model);
				default: return null;
			}
		}

		private static OrderModel ByName(string name) =>
			string.IsNullOrEmpty(name) ? null : GameData.Settings?.GetOrder(name);

		public override string Name(object thing) {
			// A slot the game shows without a name: not yet unlocked, or waiting for a pick.
			if (thing is OrderState state) {
				if (!state.started) return GameData.Text(Locked);
				if (!state.picked) return GameData.Text(ChooseAnOrder);
			}
			var model = Model(thing);
			return model != null ? model.displayName.Text : null;
		}

		public override void Render(object thing, DetailsDoc doc) {
			switch (thing) {
				case OrderState state: RenderSlot(state, doc); break;
				case OrderPickState pick: RenderPick(pick, doc); break;
				case OrderModel model: RenderModel(model, doc); break;
			}
		}

		// The states in the order the game's OrderSlot tests them.
		private static void RenderSlot(OrderState state, DetailsDoc doc) {
			var model = Model(state);
			if (state.started && !state.picked) {
				RenderToPick(state, doc);
				return;
			}
			if (state.isFailed || state.completed) {
				if (model == null) return;
				doc.Line(GameData.Text(state.isFailed ? Failed : Completed));
				WriteRewards(doc, model, state.rewards);
				return;
			}
			if (!state.started) {
				// A timer, unless the order waits for another one.
				bool waitsForOrder = model != null && model.unlockAfter != null;
				if (waitsForOrder) doc.Line(Loc.T("tooltips.order.waits_for", new { order = model.unlockAfter.displayName.Text }), model.unlockAfter);
				else if (GameData.InSettlement)
					doc.Fact(GameData.Text(UnlocksIn), GameData.MinSec(state.startTime - GameMB.GameTime));
				return;
			}
			if (model == null) return;

			WriteObjectives(doc, Logics(model, state.setIndex), state.objectives);
			if (model.canBeFailed)
				doc.Line(GameData.Text(TimeLeft, GameData.MinSec(state.timeLeft)));
			if (GameData.InSettlement && GameMB.OrdersService.CanComplete(state, model))
				doc.Line(Loc.T("tooltips.order.ready"));
			if (state.tracked) doc.Line(GameData.Text(Tracked));
			WriteRewards(doc, model, state.rewards);
		}

		private static void RenderToPick(OrderState state, DetailsDoc doc) {
			if (GameData.InSettlement) {
				var picking = GameMB.OrdersService.GetCurrentlyPickedOrder();
				if (picking != null && picking != state) doc.Line(GameData.Text(FinishPreviousPick));
			}
			// The options exist once the game has rolled them, when the pick is first opened.
			if (state.picks == null) return;
			foreach (var pick in state.picks) doc.Link(pick);
		}

		private static void RenderPick(OrderPickState pick, DetailsDoc doc) {
			var model = Model(pick);
			if (model == null) return;
			if (model.canBeFailed && pick.failed) doc.Line(GameData.Text(Failed));
			WriteObjectives(doc, Logics(model, pick.setIndex), null);
			if (model.canBeFailed) {
				doc.Line(GameData.Text(TimeLeft, GameData.MinSec(model.timeToFail)));
				doc.Text(GameData.Text(Ethereal));
			}
			WriteRewards(doc, model, pick.rewards);
		}

		private static void RenderModel(OrderModel model, DetailsDoc doc) {
			var sets = model.logicsSets;
			if (sets != null)
				for (int i = 0; i < sets.Length; i++) {
					if (sets[i] == null) continue;
					if (sets.Length > 1) doc.Heading(Loc.T("tooltips.order.variant", new { number = i + 1 }));
					WriteObjectives(doc, sets[i].logics, null);
				}
			doc.EndSection();
			if (model.canBeFailed)
				doc.Line(GameData.Text(TimeLeft, GameData.MinSec(model.timeToFail)));

			// Every reward the order can roll: one from each of the three tables.
			var possible = new List<EffectModel>();
			foreach (var table in new[] { model.rewards1, model.rewards2, model.rewards3 }) {
				if (table == null) continue;
				foreach (var entry in table)
					if (entry != null && entry.effect != null && !possible.Contains(entry.effect))
						possible.Add(entry.effect);
			}
			WriteRewards(doc, model, possible);
		}

		internal static OrderLogic[] Logics(OrderModel model, int setIndex) {
			var sets = model.logicsSets;
			return sets != null && setIndex >= 0 && setIndex < sets.Length && sets[setIndex] != null
				? sets[setIndex].logics
				: null;
		}

		// One line per objective, as the HUD writes it, then its warning when it has one.
		internal static void WriteObjectives(DetailsDoc doc, OrderLogic[] logics, ObjectiveState[] states) {
			if (logics == null) return;
			for (int i = 0; i < logics.Length; i++) {
				if (logics[i] == null) continue;
				var objective = new OrderObjective(logics[i], states != null && i < states.Length ? states[i] : null);
				doc.Line(OrderObjectiveRenderer.Summary(objective), objective);
				// How long it must hold, or within what time it must happen, is only in the
				// objective's tooltip.
				var logic = logics[i];
				if (logic.Timed || logic is GladeDiscoveryInTimeLogic || logic is RelicsResolvedInTimeLogic)
					doc.Text(OrderObjectiveRenderer.Read(() => logic.Description));
				doc.Line(OrderObjectiveRenderer.Warning(objective.Logic));
			}
		}

		private static void WriteRewards(DetailsDoc doc, OrderModel model, List<string> names) {
			var effects = new List<EffectModel>();
			if (names != null)
				foreach (string name in names) effects.Add(GameData.Effect(name));
			WriteRewards(doc, model, effects);
		}

		private static void WriteRewards(DetailsDoc doc, OrderModel model, List<EffectModel> effects) {
			effects.Add(model.reputationReward);
			bool headed = false;
			foreach (var effect in effects) {
				if (effect == null) continue;
				if (!headed) doc.Heading(GameData.Text(Rewards));
				headed = true;
				doc.Line(RewardLine(effect), effect);
			}
		}

		/// <summary>An effect as a reward, on one line: the reward slot's own two texts, the
		/// effect's name and the amount written on its icon ("Box of Tools: 6"), or the name
		/// alone. Screens that speak a reward use this, so their line and the page agree.</summary>
		public static string RewardLine(EffectModel effect) {
			if (effect == null) return null;
			string name = effect.DisplayName;
			string amount = OrderObjectiveRenderer.Read(() => effect.GetAmountText());
			return string.IsNullOrWhiteSpace(TextUtil.StripRichText(amount))
				? name
				: Loc.T("tooltips.fact", new { label = name, value = amount });
		}
	}

	/// <summary>
	/// One objective of an order, from an <see cref="OrderObjective"/> or a bare
	/// <see cref="OrderLogic"/>. What the game's OrderObjectiveTooltip shows (name, description,
	/// amount in storage), the progress line of the HUD, the warning of the objective slot, and
	/// links to what the objective concerns.
	/// </summary>
	public sealed class OrderObjectiveRenderer: DetailsRenderer {
		public override bool Handles(object thing) => thing is OrderObjective || thing is OrderLogic;

		private static OrderObjective Objective(object thing) =>
			thing as OrderObjective ?? new OrderObjective(thing as OrderLogic);

		public override string Name(object thing) {
			var logic = Objective(thing).Logic;
			return logic == null ? null : Read(() => logic.DisplayName);
		}

		public override void Render(object thing, DetailsDoc doc) {
			var objective = Objective(thing);
			var logic = objective.Logic;
			if (logic == null) return;

			doc.Text(Read(() => logic.Description));
			if (objective.State != null) doc.Line(Qualified(Read(() => logic.GetObjectiveText(objective.State)), logic, objective.State));
			else doc.Fact(Loc.T("tooltips.order.required"), Read(() => logic.GetAmountText()));
			doc.Fact(Loc.T("tooltips.stored"), Stored(logic));
			doc.Line(Warning(logic));
			WriteConcerns(logic, doc);
		}

		/// <summary>The objective as one line of its order's page: the HUD's own line for a
		/// running order ("3/10 Planks"), the name and the amount asked otherwise, then what is
		/// in storage when the objective is about something stored.</summary>
		public static string Summary(OrderObjective objective) {
			var logic = objective.Logic;
			string text = objective.State != null
				? Read(() => logic.GetObjectiveText(objective.State))
				: Unstarted(logic);
			text = Qualified(text, logic, objective.State);
			string stored = Stored(logic);
			return stored == null || string.IsNullOrEmpty(text)
				? text
				: Loc.T("tooltips.order.objective_stored", new { objective = text, stored });
		}

		/// <summary>An objective's line with what the game's leaves out. A reputation objective
		/// says which reputation counts (orders, resolve, glade events), which is otherwise only in
		/// its icon. One that must hold for a time says its target again once it holds: the game
		/// then writes the clock, or "Done", in the number's place.</summary>
		public static string Qualified(string text, OrderLogic logic, ObjectiveState state) {
			if (logic == null || string.IsNullOrEmpty(text)) return text;
			if (logic is ReputationGainedFromSourceLogic reputation)
				return Loc.T("tooltips.order.objective_from", new { objective = text, source = Read(reputation.GetSourceText) });
			if (state == null || !logic.Timed || !(state.completed || state.complyTime > 0f)) return text;
			string target = Read(() => logic.GetAmountText());
			return string.IsNullOrEmpty(target) ? text : Loc.T("tooltips.order.objective_target", new { objective = text, target });
		}

		private static string Unstarted(OrderLogic logic) {
			string name = Read(() => logic.DisplayName);
			// A delivery's name already says how much ("Deliver 10 Planks").
			if (logic is GoodLogic) return name;
			string amount = Read(() => logic.GetAmountText());
			return string.IsNullOrEmpty(amount) || string.IsNullOrEmpty(name)
				? name
				: Loc.T("tooltips.fact", new { label = name, value = amount });
		}

		// The game shows the stored amount only inside a settlement, where the storage is.
		private static string Stored(OrderLogic logic) {
			if (!GameData.InSettlement) return null;
			return Read(() => logic.HasStoredAmount ? logic.GetStoredAmount.ToString() : null);
		}

		/// <summary>The objective slot's warning (a building the settlement cannot build), or
		/// null. It reads the settlement's content, so there is none outside one.</summary>
		public static string Warning(OrderLogic logic) =>
			GameData.InSettlement ? Read(() => logic.GetWarningText()) : null;

		/// <summary>A text of an objective or an effect. Some of them read the settlement's
		/// statistics as they are built and cannot be had anywhere else: outside a settlement such
		/// a text is left out, inside one a failure is logged.</summary>
		internal static string Read(Func<string> text) {
			try {
				return text();
			} catch (Exception e) {
				if (GameData.InSettlement) Main.Log?.Error("[details] order text threw: " + e);
				return null;
			}
		}

		// What the objective is about, each a line that opens it.
		private static void WriteConcerns(OrderLogic logic, DetailsDoc doc) {
			switch (logic) {
				case GoodLogic l: LinkGood(doc, l.goodRef); break;
				case GoodProducedLogic l: LinkGood(doc, l.good); break;
				case GoodSacraficedLogic l: LinkGood(doc, l.good); break;
				case GoodSoldLogic l: LinkGood(doc, l.good); break;
				case BuildingConstructionLogic l: LinkBuilding(doc, l.building); break;
				case BuildingOwningLogic l:
					LinkBuilding(doc, l.building);
					LinkBuildings(doc, l.substitutes);
					break;
				case BuildingProductionLogic l:
					LinkGood(doc, l.good);
					LinkBuilding(doc, l.building);
					LinkBuildings(doc, l.substitutes);
					break;
				case UpgradedBuildingOwnedLogic l:
					LinkBuilding(doc, l.building);
					LinkBuildings(doc, l.substitutes);
					break;
				case NeedLogic l: LinkNeed(doc, l.need); break;
				case NeedsNotAllowedForTimeLogic l:
					LinkRace(doc, l.race);
					if (l.needs != null)
						foreach (var need in l.needs) LinkNeed(doc, need);
					break;
				case RaceAmountForTimeLogic l: LinkRace(doc, l.race); break;
				case RaceResolveForTimeLogic l: LinkRace(doc, l.race); break;
				case DynamicRaceResolveForTimeLogic l: LinkRace(doc, DynamicRace(l)); break;
				case ProfessionRaceAmountLogic l: LinkRace(doc, l.race); break;
				case StarvingVillagersAmountLogic l: LinkRace(doc, l.race); break;
				case ResolveEffectStacksForTimeLogic l:
					if (l.effect != null) doc.Link(l.effect, l.effect.displayName.Text);
					LinkRace(doc, l.race);
					break;
				case IngredientChangedLogic l:
					if (l.recipe != null && l.recipe.producedGood != null && l.recipe.producedGood.good != null)
						doc.Link(l.recipe, l.recipe.producedGood.DisplayName);
					break;
				case RelicIngredientChangedLogic l: LinkBuilding(doc, l.model); break;
				case WaterUsedLogic l:
					if (l.water != null) LinkGood(doc, l.water.good);
					break;
				case EnginesAmountLogic l:
					if (l.rainpunkType != null && l.rainpunkType.water != null) LinkGood(doc, l.rainpunkType.water.good);
					break;
			}
		}

		// The game's own lookup: the species at an index of the settlement's, or of all of them
		// outside one.
		private static RaceModel DynamicRace(DynamicRaceResolveForTimeLogic logic) {
			var races = GameData.InSettlement ? GameMB.RacesService.Races : GameData.Settings?.Races;
			return races != null && logic.raceIndex >= 0 && logic.raceIndex < races.Length
				? races[logic.raceIndex]
				: null;
		}

		private static void LinkGood(DetailsDoc doc, GoodRef good) {
			if (good != null) LinkGood(doc, good.good);
		}

		private static void LinkGood(DetailsDoc doc, GoodModel good) {
			if (good != null) doc.Link(good, good.displayName.Text);
		}

		private static void LinkBuilding(DetailsDoc doc, BuildingModel building) {
			if (building != null) doc.Link(building, building.displayName.Text);
		}

		private static void LinkBuildings(DetailsDoc doc, BuildingModel[] buildings) {
			if (buildings == null) return;
			foreach (var building in buildings) LinkBuilding(doc, building);
		}

		private static void LinkNeed(DetailsDoc doc, NeedModel need) {
			if (need != null && need.effect != null) doc.Link(need, need.DisplayName);
		}

		private static void LinkRace(DetailsDoc doc, RaceModel race) {
			if (race != null) doc.Link(race, race.displayName.Text);
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	public static partial class DetailsDev {
		/// <summary>The order with this model name, or the first whose name contains the text,
		/// ignoring case.</summary>
		public static OrderModel Order(string name) {
			var orders = GameData.Settings.orders;
			foreach (var order in orders)
				if (order.Name == name) return order;
			foreach (var order in orders)
				if (order.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return order;
			return null;
		}

		/// <summary>A slot of the settlement's orders popup, from 0.</summary>
		public static OrderState ActiveOrder(int index) {
			var orders = GameMB.OrdersService.Orders;
			return index >= 0 && index < orders.Count ? orders[index] : null;
		}

		/// <summary>An option of the pick for the order slot <paramref name="order"/>, from 0.
		/// This rolls the options if the game has not yet, as opening the pick does.</summary>
		public static OrderPickState OrderPick(int order, int pick) {
			var state = ActiveOrder(order);
			if (state == null) return null;
			var picks = GameMB.OrdersService.GetPicksFor(state);
			return pick >= 0 && pick < picks.Count ? picks[pick] : null;
		}

		/// <summary>An objective of the order slot <paramref name="order"/>, with its
		/// progress.</summary>
		public static Renderers.OrderObjective Objective(int order, int objective) {
			var state = ActiveOrder(order);
			if (state == null || string.IsNullOrEmpty(state.model)) return null;
			var logics = GameData.Settings.GetOrder(state.model).GetLogics(state);
			if (objective < 0 || objective >= logics.Length) return null;
			return new Renderers.OrderObjective(logics[objective],
				state.objectives != null && objective < state.objectives.Length ? state.objectives[objective] : null);
		}

		/// <summary>An objective of an order model's first set, with no progress.</summary>
		public static OrderLogic ObjectiveOf(string order, int objective) {
			var model = Order(order);
			if (model == null || model.logicsSets == null || model.logicsSets.Length == 0) return null;
			var logics = model.logicsSets[0].logics;
			return objective >= 0 && objective < logics.Length ? logics[objective] : null;
		}
	}
}
#endif
