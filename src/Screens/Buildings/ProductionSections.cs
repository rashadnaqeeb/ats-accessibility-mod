using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using ATSAccessibility.Screens.Economy;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Buildings.UI;
using Eremite.Buildings.UI.Rainpunk;
using Eremite.Model;
using Eremite.View.HUD;
using Eremite.View.UI;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Screens.Buildings {
	/// <summary>
	/// The parts production panels share, each declared from the game's own sub-panel: the goods
	/// waiting in the building, the ingredients brought to it, rainpunk engines, fuel rods, the
	/// blight fuel bar and the water readout. A layout calls the ones its panel has.
	/// </summary>
	public static class ProductionSections {
		// ---- produced goods ----

		/// <summary>The goods the building holds until a hauler takes them. Enter asks for a good
		/// to be collected now (the slot's click); Backspace, or Shift and Enter, asks for it to be
		/// collected always.</summary>
		public static void Storage(GraphBuilder b, BuildingStoragePanel storage) {
			if (!GraphBuilderControls.Shown(storage)) return;
			bool any = false;
			foreach (var slot in storage.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				any = true;
				var held = slot;
				// Keyed by the good: the game deals the slots out again as goods come and go.
				Func<string> asked = () => held.constantDeliveryMarker.activeSelf ? Loc.T("buildings.storage.always")
					: held.deliveryMarker.activeSelf ? Loc.T("buildings.storage.requested") : null;
				// After a press: what is asked for now, "off" when nothing is. The parts are read
				// on arrival only, so a press is not answered twice.
				Func<string> now = () => asked() ?? Loc.T("common.value.off");
				var node = ControlNodes.Button(held.multiButton, () => Spoken.GoodName(held.good))
					.WithValue(() => held.good.amount.ToString(), live: false)
					.WithValue(asked, live: false)
					.WithResult(held.multiButton, now)
					.WithModifiedClick(held.multiButton, ClickModifier.More, now)
					.WithThing(() => held.good);
				b.AddItem(BuildingNodes.Id(storage, "good:" + held.good.name), node);
			}
			if (!any) b.Line(storage, "empty", () => Loc.T("buildings.empty"));
		}

		// ---- ingredients ----

		/// <summary>The ingredients already carried into the building. Enter on one sends it back
		/// to the warehouse (the slot's own button).</summary>
		public static void IngredientsStorage(GraphBuilder b, Component panel, IList<IngredientsStorageSlot> slots) {
			if (!GraphBuilderControls.Shown(panel)) return;
			bool any = false;
			foreach (var slot in slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				any = true;
				var held = slot;
				// Keyed by the good: a slot passes to the next good when one runs out.
				b.AddItem(BuildingNodes.Id(panel, "good:" + held.good.name),
					ControlNodes.Button(held.removeButton, () => Loc.T("buildings.ingredients.return", new { goods = Spoken.Good(held.good) }))
						.WithThing(() => held.good));
			}
			if (!any) b.Line(panel, "empty", () => Loc.T("buildings.empty"));
		}

		// ---- rainpunk ----

		/// <summary>A workshop's rainpunk: the unlock button while it is locked; otherwise one
		/// line per engine (Left and Right lower and raise the pressure asked for, as right and
		/// left click on the gauge do; the value names the perk the level adds), the stop button,
		/// the water the engines use a minute and the blightrot the water use is building up.</summary>
		public static void Rainpunk(GraphBuilder b, BuildingRainpunkPanel rainpunk) {
			if (!GraphBuilderControls.Shown(rainpunk)) return;
			if (rainpunk.lockedContent.activeSelf) {
				var unlock = b.Button(rainpunk.unlockButton, () => rainpunk.unlockCounter.text)
					.WithControlDetails(rainpunk.unlockButtonTooltipTrigger);
				// Unlocking swaps the whole content: land on the first engine, not outside the section.
				unlock.OnActivate = () => {
					if (!Press.Left(rainpunk.unlockButton)) { ControlNodes.Refuse(); return; }
					if (!rainpunk.lockedContent.activeSelf) Navigation.FocusStop(BuildingSections.StopKey(BuildingSections.Rainpunk));
				};
				// The game greys the button while the village cannot pay the price it shows.
				unlock.WithRefusal(() => EconomyParts.NotEnough(rainpunk.workshop.GetRainpunkUnlockPrice()));
				foreach (var type in rainpunk.waterSlots) {
					if (!GraphBuilderControls.Shown(type) || type.water == null) continue;
					var shown = type;
					b.Line(shown, "water", () => shown.water.displayName.Text).WithControlDetails(shown.waterTrigger);
				}
				return;
			}
			int number = 0;
			foreach (var engine in rainpunk.engineSlots) {
				if (!GraphBuilderControls.Shown(engine)) continue;
				Engine(b, engine, ++number);
			}
			var stop = b.Button(rainpunk.stopButton);
			stop.OnActivate = () => {
				// With no level asked for the game only plays its failed sound.
				bool running = rainpunk.GetRequestedPressure() > 0;
				if (!Press.Left(rainpunk.stopButton) || !running) ControlNodes.Refuse();
			};
			stop.WithResult(() => Loc.T("buildings.rainpunk.stopped"))
				.WithRefusal(() => rainpunk.GetRequestedPressure() > 0 ? null : Loc.T("maptools.engines.already_stopped"));
			var water = rainpunk.waterSlot;
			// Where the game shows how much of the unit last drawn is left, which says little:
			// how much water the engines use now.
			if (water != null)
				b.Line(water, "water", () => BuildingNodes.Fact(Spoken.GoodName(water.good),
						Loc.T("buildings.rainpunk.rate", new { amount = Rate(rainpunk.workshop) })))
					.WithThing(() => water.good);
			if (rainpunk.tankBar != null) b.Text(rainpunk.tankBar.tankCounter).WithControlDetails(rainpunk.tankBar);
			b.Line(rainpunk.blightBar, "blight", () => BuildingNodes.Fact(Loc.T("buildings.rainpunk.blight"),
					Loc.T("common.value.percent", new { value = Mathf.RoundToInt(rainpunk.GetBlightBar() * 100f) })))
				.WithControlDetails(rainpunk.blightBarTrigger);
		}

		// Water a minute, as the game takes it: each engine's rate times the level it runs at, times
		// its workers or its production cycles under way.
		private static float Rate(Eremite.Buildings.Workshop workshop) {
			float perSecond = 0f;
			for (int i = 0; i < workshop.state.engines.Length; i++)
				perSecond += workshop.model.GetEngineFor(i).waterPerSec * workshop.GetEngineCurrentLevel(i);
			return Mathf.Round(perSecond * 600f) / 10f;
		}

		private static void Engine(GraphBuilder b, EnginePanel engine, int number) {
			var gauge = engine.pressureButton;
			// The game's own label is the engine's name and a counter, "Engine I (1/3)": the level it
			// runs at and its highest. The counter goes: the value is the level asked for, which is
			// what the gauge sets, with the perk of that level and what it does; the description is
			// what the engine does now.
			Func<string> name = () => {
				string label = engine.labelText != null ? Counter.Replace(engine.labelText.text ?? "", "").Trim() : "";
				return label.Length > 0 ? label : Loc.T("buildings.rainpunk.engine", new { number });
			};
			Func<string> value = () => {
				int asked = Mathf.RoundToInt(engine.RequestedLevel);
				int shown = 0;
				foreach (var perk in engine.perksSlots) {
					if (!GraphBuilderControls.Shown(perk) || ++shown != asked) continue;
					var model = PerkOf(perk);
					string does = model != null ? EffectFacts.OneLine(EffectFacts.Try(() => model.GetDescription(perk.workshop))) : null;
					return Spoken.Join(asked.ToString(), model?.DisplayName, does);
				}
				return asked.ToString();
			};
			// At either end the game takes the click and only plays its failed sound. Enter and
			// Backspace say which end; Left and Right stay silent there, as on any value.
			Action<bool> raise = told => {
				bool full = engine.RequestedLevel >= engine.MaxLevel;
				ControlNodes.Click(gauge, dead: full, () => told ? Loc.T("maptools.priority.maximum") : null);
			};
			Action<bool> lower = told => {
				bool off = engine.RequestedLevel <= 0f;
				ControlNodes.RightClick(gauge, dead: off, () => told ? Loc.T("maptools.priority.minimum") : null);
			};
			var node = GraphNodes.Slider(name, value, (sign, large) => { if (sign > 0) raise(false); else lower(false); }, () => Press.Usable(gauge));
			node.StateText = ControlNodes.Unrefused(value);
			node.OnActivate = () => raise(true);
			node.OnSecondary = () => lower(true);
			node.With(GraphNodes.TooltipPart(() => Running(engine)));
			if (engine.usageTooltipTrigger != null) node.OnDetails = Details.OfControl(engine.usageTooltipTrigger);
			b.AddItem(ControlNodes.Id(gauge), node);
		}

		// The counter at the end of an engine's label, in round or full-width brackets.
		private static readonly Regex Counter = new Regex(@"\s*[(（][^(（]*/[^(（]*[)）]\s*$");

		// What an engine does now: the perk of each level it runs at, as a total ("Low Strain +10
		// total") so that it is not heard as the level's own amount again, and the water it uses.
		private static string Running(EnginePanel engine) {
			var workshop = engine.workshop;
			var state = engine.state;
			if (workshop == null || state == null) return null;
			if (state.level <= 0) return state.requestedLevel > 0 ? Loc.T("buildings.rainpunk.idle") : null;
			var perks = new List<BuildingPerkModel>();
			var counts = new List<int>();
			foreach (var level in workshop.model.GetRainpunkLevelsFor(state.index)) {
				if (level.level > state.level) continue;
				var perk = GameMB.RainpunkService.GetPerkFor(workshop, state.index, level);
				if (perk == null) continue;
				int at = perks.IndexOf(perk);
				if (at >= 0) { counts[at]++; continue; }
				perks.Add(perk);
				counts.Add(1);
			}
			var parts = new List<string>();
			for (int i = 0; i < perks.Count; i++) {
				var perk = perks[i];
				string amount = Times(EffectFacts.OneLine(EffectFacts.Try(() => perk.GetAmountText())), counts[i]);
				parts.Add(string.IsNullOrEmpty(amount) ? perk.DisplayName
					: perk.DisplayName + " " + Loc.T("buildings.rainpunk.total", new { amount }));
			}
			float perMinute = workshop.model.GetEngineFor(state.index).waterPerSec * workshop.GetEngineCurrentLevel(state.index) * 60f;
			parts.Add(Loc.T("buildings.rainpunk.rate", new { amount = Mathf.Round(perMinute * 10f) / 10f }));
			return Spoken.Join(parts);
		}

		// An amount ("+50%") as many times over: the number in it multiplied.
		private static string Times(string amount, int times) {
			if (string.IsNullOrEmpty(amount) || times == 1) return amount;
			var number = Regex.Match(amount, @"\d+(?:[.,]\d+)?");
			if (!number.Success) return amount;
			bool comma = number.Value.Contains(",");
			float value = float.Parse(number.Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) * times;
			string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
			if (comma) text = text.Replace('.', ',');
			return amount.Substring(0, number.Index) + text + amount.Substring(number.Index + number.Length);
		}

		// The perk an engine level gives in this workshop, asked the way the slot itself asks.
		private static BuildingPerkModel PerkOf(RainpunkPerkSlot slot)
			=> slot.workshop != null ? GameMB.RainpunkService.GetPerkFor(slot.workshop, slot.engineIndex, slot.level) : null;

		/// <summary>The fuel rod of a rainpunk workshop: the button that inserts one, its charge,
		/// its price, and the two effects a rod brings.</summary>
		public static void FuelRods(GraphBuilder b, FuelRodsPanel rods) {
			if (!GraphBuilderControls.Shown(rods)) return;
			b.Line(rods.counter, "charge", () => BuildingNodes.Fact(Loc.T("buildings.rods.charge"), rods.counter.text));
			b.Button(rods.button)
				.WithResult(rods.button, () => BuildingNodes.Fact(Loc.T("buildings.rods.charge"), rods.counter.text))
				.WithValue(() => Spoken.Good(rods.rodSlot.good))
				.WithThing(() => rods.rodSlot.good)
				// The game greys the button while the warehouse lacks the rod's price.
				.WithRefusal(() => EconomyParts.NotEnough(rods.rodSlot.good));
			var gain = rods.positiveSlot;
			if (GraphBuilderControls.Shown(gain) && gain.model != null)
				b.Line(gain, "perk", () => gain.model.DisplayName)
					.WithThing<object>(() => new BuildingPerkDetails(gain.model, gain.building));
			CommonSections.Effect(b, rods.negativeSlot);
		}

		// ---- blight ----

		/// <summary>The blight fuel bar of a blight post or a hydrant: the fuel in the warehouse
		/// against the cysts waiting to be burned.</summary>
		public static void BlightFuel(GraphBuilder b, BlightFuelPanel fuel) {
			if (!GraphBuilderControls.Shown(fuel)) return;
			// The cysts are counted as the panel counts them for its bar.
			b.Line(fuel, "fuel", () => {
				int count = GameMB.BlightService.CountGlobalFreeCysts();
				return Loc.T("buildings.blight.fuel", new {
					goods = Spoken.Good(fuel.slot.good), cysts = Localization.Plurals.Text("map.tile.cysts", count, new { count }),
				});
			}).WithThing(() => fuel.slot.good);
		}

		// ---- water ----

		/// <summary>What a rain collector or a geyser pump shows: the water it gives, how much per
		/// run and how long a run takes, and how full that water's tanks are.</summary>
		public static void Water(GraphBuilder b, Func<WaterModel> water, TMP_Text amount, TMP_Text time, WaterTankBar tank, SimpleTooltipRemoteTrigger trigger) {
			if (!GraphBuilderControls.Shown(amount)) return;
			b.Line(amount, "water", () => Loc.T("buildings.recipe.output_timed", new {
				goods = GameData.Amount(amount.text, water()?.displayName.Text),
				time = time.text,
			})).WithControlDetails(trigger);
			if (tank != null) b.Text(tank.tankCounter).WithControlDetails(tank);
		}
	}
}
