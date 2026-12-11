using System;
using System.Collections.Generic;
using System.Linq;
using Eremite;
using Eremite.Buildings;
using Eremite.Characters;
using Eremite.Characters.Automatons;
using Eremite.Characters.Villagers;
using Eremite.Model;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// The worker keys of the settlement map, which work with no panel open:
	///
	/// - W: the workers of the building under the cursor.
	/// - Right and Left bracket: choose the species the next "add worker" uses.
	/// - Shift+Right bracket and Shift+Left bracket: add a worker of that species, remove one.
	/// The brackets act only on a building that takes workers, and work in its panel too. Priorities are
	/// <see cref="MapPriority"/>'s keys.
	/// - Period and Comma: jump to the next and previous building that takes workers now.
	/// - Shift+Period and Shift+Comma: which kind of building Period and Comma visit.
	///
	/// Adding and removing make the calls the game's own worker slot makes
	/// (<c>BuildingWorkerSlot</c>), with its checks and sounds. The only state kept between presses
	/// is the player's own choice: the species, the filter, and the last building visited.
	/// </summary>
	internal static class WorkerKeys {
		// The player's choices. Everything else is read live.
		private static RaceModel _species;
		private static Category _category;
		private static object _settlement; // the settlement the last visit belongs to
		private static ProductionBuilding _visited;
		private static string _visitedName;
		private static Vector2Int _visitedField;

		private enum Category { All, Gathering, Production, Service, Events }
		private const int CategoryCount = 5;

		public static void RegisterInput() {
			Reset();
			var keys = SettlementMap.Keys;
			keys.Register("settlement.tools.workerSummary", "maptools.bind.workerSummary", Summary)
				.AddBinding(Key.W);
			keys.Register("settlement.tools.workerNext", "maptools.bind.workerNext", () => Bracket(+1, false))
				.HelpAs("maptools.bind.workerEither").AddBinding(Key.RightBracket);
			keys.Register("settlement.tools.workerPrevious", "maptools.bind.workerPrevious", () => Bracket(-1, false))
				.HelpAs("maptools.bind.workerEither").AddBinding(Key.LeftBracket);
			keys.Register("settlement.tools.workerAdd", "maptools.bind.workerAdd", () => Bracket(+1, true))
				.HelpAs("maptools.bind.workerChange").AddBinding(Key.RightBracket, shift: true);
			keys.Register("settlement.tools.workerRemove", "maptools.bind.workerRemove", () => Bracket(-1, true))
				.HelpAs("maptools.bind.workerChange").AddBinding(Key.LeftBracket, shift: true);
			keys.Register("settlement.tools.workplaceNext", "maptools.bind.workplaceNext", () => CycleBuilding(+1))
				.HelpAs("maptools.bind.workplaceEither").AddBinding(Key.Period);
			keys.Register("settlement.tools.workplacePrevious", "maptools.bind.workplacePrevious", () => CycleBuilding(-1))
				.HelpAs("maptools.bind.workplaceEither").AddBinding(Key.Comma);
			keys.Register("settlement.tools.workplaceFilterNext", "maptools.bind.workplaceFilterNext", () => CycleCategory(+1))
				.HelpAs("maptools.bind.workplaceFilterEither").AddBinding(Key.Period, shift: true);
			keys.Register("settlement.tools.workplaceFilterPrevious", "maptools.bind.workplaceFilterPrevious", () => CycleCategory(-1))
				.HelpAs("maptools.bind.workplaceFilterEither").AddBinding(Key.Comma, shift: true);
		}

		/// <summary>Forget the player's choices: the module is unloading or loading again.</summary>
		public static void Reset() {
			_species = null;
			_category = Category.All;
			_settlement = null;
			ForgetVisit();
		}

		private static void ForgetVisit() {
			_visited = null;
			_visitedName = null;
			_visitedField = default(Vector2Int);
		}

		// ---- the keys ----

		private static void Summary() {
			var tile = SettlementMap.Cursor.Tile;
			if (tile == null) return;
			var building = tile.VisibleBuilding;
			MapToolsRegistration.Say(building == null ? Loc.T("maptools.workers.no_building") : SummaryOf(building));
		}

		// A bracket: the species (alone) or a worker (with Shift), on a building that takes workers.
		// Elsewhere it says why not and does nothing: priorities have their own keys.
		private static void Bracket(int direction, bool shift) {
			var tile = SettlementMap.Cursor.Tile;
			if (tile == null) return;
			Bracket(tile.VisibleBuilding, direction, shift);
		}

		/// <summary>The same keys in a building's panel, on the building it shows.</summary>
		internal static void Bracket(Building building, int direction, bool shift) {
			string refusal = Refusal(building);
			if (refusal != null) {
				MapToolsRegistration.Say(refusal);
				return;
			}
			if (!shift) {
				CycleSpecies(direction, building);
				return;
			}
			MapToolsRegistration.Say(direction > 0 ? AddWorker(building) : RemoveWorker(building));
		}

		// ---- the summary ----

		/// <summary>"3/3: 2 Humans, Farming Proficiency, 1 Harpy", then the specialists who live in
		/// the settlement and do not work here, "Farming Proficiency: Foxes"; or why the building
		/// takes no workers.</summary>
		private static string SummaryOf(Building building) {
			string refusal = Refusal(building);
			if (refusal != null) return refusal;
			var production = (ProductionBuilding)building;
			int count = production.CountWorkers();
			int max = production.Workplaces.Length;

			var parts = new List<string>();
			var workers = WorkersOf(production);
			parts.Add(workers == null
				? Loc.T("maptools.workers.count", new { count, max })
				: Loc.T("maptools.workers.count_with", new { count, max, workers }));
			parts.AddRange(LooseAutomatons(production));
			string here = string.Join(", ", parts);
			// Every species has an effect as a firekeeper: at a hearth only the one at work is said.
			if (production is Hearth) return here;
			// A sentence each, or they would sound like the workers'.
			return string.Join(". ", new[] { here }.Concat(Specialties(production)));
		}

		// Why the building's workers cannot be managed, or null when they can.
		private static string Refusal(Building building) {
			if (building == null) return Loc.T("maptools.workers.no_building");
			if (!building.IsFinished()) return Loc.T("maptools.workers.under_construction");
			if (!(building is ProductionBuilding production) || production.Workplaces.Length == 0)
				return Loc.T("maptools.workers.no_slots");
			// A port takes workers whenever its panel does, as the panel's own slots do: Period and
			// Comma only visit it while it waits for them.
			if (!production.AreWorkplacesActive || (!(production is Port) && !WorkersWanted(production))) return Loc.T("maptools.workers.not_needed");
			return null;
		}

		// Whether workers do anything here now. The game's worker panel hides with its workplaces
		// inactive (BuildingWorkersPanel.Show: a storage before haulers are unlocked). A port wants
		// them between the decision and the expedition's start (Port.UpdateWorkersIndicator); a
		// relic before its investigation (when it has workplaces), while it is investigated, and
		// while rewards wait to be carried out.
		private static bool WorkersWanted(ProductionBuilding building) {
			if (!building.AreWorkplacesActive) return false;
			if (building is Port port) return port.WasDecisionMade() && !port.WasExpeditionStarted();
			if (building is Relic relic) {
				if (!relic.IsInvestigationStarted()) return relic.HasAnyWorkplace();
				if (!relic.IsInvestigationFinished()) return true;
				return relic.state.rewards != null && !relic.AllRewardsUnloaded();
			}
			return true;
		}

		// The workers in the slots, counted by species and by kind of automaton. Null when empty.
		private static string WorkersOf(ProductionBuilding building) {
			var tally = new Tally();
			foreach (int id in building.Workers) {
				var actor = ActorOf(id);
				if (actor is Villager villager) tally.Add(villager.raceModel);
				else if (actor is Automaton automaton) tally.Add(automaton.model);
			}
			return tally.Count == 0 ? null : string.Join(", ", tally.Phrases(building));
		}

		// Automatons that belong to the building without taking a slot (a storage's haulers).
		private static IEnumerable<string> LooseAutomatons(ProductionBuilding building) {
			var tally = new Tally();
			var service = GameMB.AutomatonsService;
			foreach (int id in building.ProductionBuildingState.looseAutomatons)
				if (service.IsAlive(id)) tally.Add(service.GetAutomaton(id).model);
			return tally.Phrases();
		}

		// For each of the building's specializations (the active, shown tags, as the game's panel
		// lists them in BuildingModel.GetTagsIconsText), the species of the settlement that are
		// specialists in it and have nobody in the building: "Woodworking Proficiency: Beavers,
		// Humans". A characteristic whose perk is a resolve effect makes the work comfortable; any
		// other makes it proficient.
		private static IEnumerable<string> Specialties(ProductionBuilding building) {
			var villagers = GameMB.VillagersService;
			var working = new HashSet<RaceModel>();
			foreach (int id in building.Workers)
				if (ActorOf(id) is Villager villager) working.Add(villager.raceModel);
			foreach (var tag in building.Tags) {
				if (tag == null || !building.IsTagActive(tag) || !tag.ShouldBeShown()) continue;
				string specialty = tag.displayName.Text;
				if (string.IsNullOrEmpty(specialty)) continue;
				RaceCharacteristicModel first = null;
				var species = new List<string>();
				foreach (var race in MB.Settings.Races) {
					if (race == null || working.Contains(race) || villagers.GetAliveRaceAmount(race.Name) <= 0) continue;
					var characteristic = CharacteristicFor(race, tag);
					if (characteristic == null) continue;
					if (first == null) first = characteristic;
					species.Add(race.pluralName.Text);
				}
				if (first == null) continue;
				yield return Loc.T("maptools.workers.specialists",
					new { specialty, kind = KindOf(first), species = string.Join(", ", species) });
			}
		}

		private static string KindOf(RaceCharacteristicModel characteristic) {
			bool comfort = characteristic.effect is VillagerResolveEffectPerkModel || characteristic.effect is VillagerGrowingResolveEffectPerkModel;
			return Loc.T(comfort ? "maptools.workers.comfort" : "maptools.workers.efficiency");
		}

		/// <summary>What a species is good at in this building: "Woodworking Proficiency", or the
		/// effect it has as a firekeeper, "Beacon: Impatience grows 25%
		/// slower. Human firekeepers create a special link with the Citadel". The game's ring of species shows the first as icons on
		/// the species and the second as its tooltip. Null when it is no specialist here.</summary>
		public static string SpecialtyOf(RaceModel race, Building building) {
			if (building == null || building.BuildingModel.tags == null) return null;
			var parts = new List<string>();
			foreach (var tag in building.BuildingModel.tags) {
				if (tag == null || !building.IsTagActive(tag)) continue;
				var characteristic = CharacteristicFor(race, tag);
				if (characteristic == null) continue;
				if (tag.showTooltip && characteristic.globalEffect != null)
					parts.Add(Loc.T("tooltips.fact", new {
						label = TextUtil.StripRichText(characteristic.globalEffect.DisplayName),
						value = TextUtil.FirstSentenceLast(TextUtil.StripRichText(characteristic.globalEffect.Description)),
					}));
				else if (tag.ShouldBeShown())
					parts.Add(Loc.T("maptools.workers.specialty_own", new { specialty = tag.displayName.Text, kind = KindOf(characteristic) }));
			}
			return parts.Count == 0 ? null : string.Join(", ", parts);
		}

		// RaceModel.GetCharacteristicsFor asserts the race has one; this answers null instead.
		internal static RaceCharacteristicModel CharacteristicFor(RaceModel race, BuildingTagModel tag) {
			if (race == null || race.characteristics == null) return null;
			foreach (var c in race.characteristics)
				if (c != null && c.tag == tag) return c;
			return null;
		}

		private static Actor ActorOf(int id) {
			if (id <= 0 || !GameMB.ActorsService.HasActor(id)) return null;
			return GameMB.ActorsService.GetActor(id);
		}

		// ---- the species ----

		// The species the game's races menu offers (RacesMenu.SetUpSlot): those revealed in this
		// settlement, in the game's order.
		private static List<RaceModel> Species() {
			var list = new List<RaceModel>();
			foreach (var race in MB.Settings.Races)
				if (race != null && GameMB.RacesService.IsRevealed(race)) list.Add(race);
			return list;
		}

		// The species the next "add" uses: the player's choice while it is still offered, else the
		// first one.
		private static RaceModel ChosenSpecies() {
			var species = Species();
			if (species.Count == 0) return null;
			return species.Contains(_species) ? _species : species[0];
		}

		private static void CycleSpecies(int direction, Building building) {
			var species = Species();
			if (species.Count == 0) {
				MapToolsRegistration.Say(Loc.T("maptools.workers.no_free"));
				return;
			}
			int at = species.IndexOf(ChosenSpecies());
			_species = species[(at + direction + species.Count) % species.Count];
			// The species' own call, as picking it in the game's species row plays (RacesHUD.PlayPickSound).
			var call = _species.avatarClickSound;
			if (call != null) MB.SoundsManager.PlaySoundEffect(call.GetSound());
			int count = FreeOf(_species);
			string line = Loc.T("maptools.workers.species_free", new { species = _species.displayName.Text, count });
			string specialty = SpecialtyOf(_species, building);
			MapToolsRegistration.Say(specialty == null ? line : line + ", " + specialty);
		}

		// RacesMenu.CanBePicked and BuildingWorkerSlot.AnyVillagerAvailableFrom.
		private static int FreeOf(RaceModel race) => GameMB.VillagersService.GetDefaultProfessionAmount(race.Name);

		// ---- adding and removing ----

		// BuildingWorkerSlot.OnClick on the first empty slot, with the chosen species already picked:
		// TryAssign checks for a free villager of that species (a failed sound if none), then
		// AssaignRace sets the profession of the villager the game would choose.
		private static string AddWorker(Building building) {
			string refusal = Refusal(building);
			if (refusal != null) return refusal;
			var production = (ProductionBuilding)building;
			int slot = -1;
			for (int i = 0; i < production.Workplaces.Length; i++) {
				if (production.IsWorkplaceFree(i)) { slot = i; break; }
			}
			if (slot < 0) return Loc.T("maptools.workers.full");

			var race = ChosenSpecies();
			if (race == null) return Loc.T("maptools.workers.no_free");
			string species = race.displayName.Text;
			if (FreeOf(race) <= 0) {
				MB.SoundsManager.PlayFailedSound(); // BuildingWorkerSlot.ShowNotEnoughVillagers
				return Loc.T("maptools.workers.no_free_species", new { species });
			}
			var villagers = GameMB.VillagersService;
			var villager = villagers.GetDefaultProfessionVillager(race.Name, production);
			if (villager == null) return Loc.T("maptools.workers.assign_failed");
			villagers.SetProfession(villager, production.Profession, production, slot);

			if (!(ActorOf(production.Workers[slot]) is Villager assigned)) return Loc.T("maptools.workers.assign_failed");
			return Loc.T("maptools.workers.assigned", new { name = NameOf(assigned), species });
		}

		// BuildingWorkerSlot.OnRightClick on one slot: a slot held by an automaton refuses
		// (IsBoundToWorkplace), else UnassaignVillager releases the villager and plays the button
		// sound. The slot chosen is the last one held by the chosen species, else the last held by
		// any villager.
		private static string RemoveWorker(Building building) {
			string refusal = Refusal(building);
			if (refusal != null) return refusal;
			var production = (ProductionBuilding)building;
			var chosen = ChosenSpecies();
			Villager target = null, fallback = null;
			var workers = production.Workers;
			for (int i = workers.Length - 1; i >= 0; i--) {
				if (!(ActorOf(workers[i]) is Villager villager) || villager.IsBoundToWorkplace) continue;
				if (fallback == null) fallback = villager;
				if (chosen != null && villager.raceModel == chosen) { target = villager; break; }
			}
			target = target ?? fallback;
			if (target == null) {
				MB.SoundsManager.PlayFailedSound(); // BuildingWorkerSlot.OnRightClick on an empty slot
				return Loc.T("maptools.workers.no_workers");
			}

			string name = NameOf(target);
			GameMB.VillagersService.ReleaseFromProfession(target);
			MB.SoundsManager.PlayButtonSound();
			return Loc.T("maptools.workers.removed", new { name });
		}

		private static string NameOf(Villager villager) {
			string name = villager.state.name;
			return string.IsNullOrEmpty(name) ? villager.raceModel.displayName.Text : name;
		}

		// ---- visiting buildings with workers ----

		private static void CycleCategory(int direction) {
			_category = (Category)(((int)_category + direction + CategoryCount) % CategoryCount);
			ForgetVisit();
			string key;
			switch (_category) {
				case Category.Gathering: key = "maptools.workers.category.gathering"; break;
				case Category.Production: key = "maptools.workers.category.production"; break;
				case Category.Service: key = "maptools.workers.category.service"; break;
				case Category.Events: key = "maptools.workers.category.events"; break;
				default: key = "maptools.workers.category.all"; break;
			}
			MapToolsRegistration.Say(Loc.T(key));
		}

		// Which filter a building belongs to, by its class. Buildings of no listed class are only
		// in "all".
		private static Category? CategoryOf(ProductionBuilding building) {
			switch (building) {
				case Camp _: case GathererHut _: case Farm _: case FishingHut _:
				case Mine _: case Extractor _: case RainCatcher _: case Collector _:
					return Category.Gathering;
				case Workshop _: case BlightPost _:
					return Category.Production;
				case Hearth _: case Institution _: case Storage _:
					return Category.Service;
				case Port _: case Relic _:
					return Category.Events;
				default:
					return null;
			}
		}

		// The finished buildings that take workers now, in the current filter, by name, then place.
		// An event only once the player has started it.
		private static List<ProductionBuilding> Workplaces() {
			var list = new List<ProductionBuilding>();
			foreach (var building in GameMB.BuildingsService.ProductionBuildings) {
				if (building == null || building.Destroyed || !building.IsFinished()) continue;
				if (building.Workplaces.Length == 0 || !WorkersWanted(building)) continue;
				if (building is Relic relic && !relic.IsInvestigationStarted()) continue;
				if (_category != Category.All && CategoryOf(building) != _category) continue;
				if (string.IsNullOrEmpty(building.DisplayName)) continue;
				list.Add(building);
			}
			list.Sort((a, b) => Compare(a.DisplayName, a.Field, b.DisplayName, b.Field));
			return list;
		}

		private static int Compare(string nameA, Vector2Int fieldA, string nameB, Vector2Int fieldB) {
			int c = string.Compare(nameA, nameB, StringComparison.CurrentCultureIgnoreCase);
			if (c != 0) return c;
			c = fieldA.x.CompareTo(fieldB.x);
			return c != 0 ? c : fieldA.y.CompareTo(fieldB.y);
		}

		private static void CycleBuilding(int direction) {
			if (!SettlementMap.Loaded) return;
			// A visit in another settlement is no place to go on from here.
			object settlement = Eremite.Controller.GameController.Instance;
			if (!ReferenceEquals(settlement, _settlement)) {
				_settlement = settlement;
				ForgetVisit();
			}
			var list = Workplaces();
			if (list.Count == 0) {
				MapToolsRegistration.Say(Loc.T(NoneKey()));
				return;
			}
			var next = list[NextIndex(list, direction)];
			// Gone round from one end of the order to the other: the menus' wrap sound.
			if (_visitedName != null) {
				int order = Compare(next.DisplayName, next.Field, _visitedName, _visitedField);
				if (direction > 0 ? order <= 0 : order >= 0) UI.Controls.FocusShow.Wrapped();
			}
			_visited = next;
			_visitedName = next.DisplayName;
			_visitedField = next.Field;
			SettlementMap.Cursor.JumpTo(next.Field, announce: false);
			MapToolsRegistration.Say(Loc.T("maptools.workers.visit", new { name = next.DisplayName, summary = SummaryOf(next) }));
		}

		// The next building after the last one visited. If that one is gone or no longer in the
		// filter, the next after where it stood in the order.
		private static int NextIndex(List<ProductionBuilding> list, int direction) {
			int count = list.Count;
			int at = _visited == null ? -1 : list.IndexOf(_visited);
			if (at >= 0) return (at + direction + count) % count;
			if (_visitedName == null) return direction > 0 ? 0 : count - 1;
			if (direction > 0) {
				for (int i = 0; i < count; i++)
					if (Compare(list[i].DisplayName, list[i].Field, _visitedName, _visitedField) > 0) return i;
				return 0;
			}
			for (int i = count - 1; i >= 0; i--)
				if (Compare(list[i].DisplayName, list[i].Field, _visitedName, _visitedField) < 0) return i;
			return count - 1;
		}

		private static string NoneKey() {
			switch (_category) {
				case Category.Gathering: return "maptools.workers.none.gathering";
				case Category.Production: return "maptools.workers.none.production";
				case Category.Service: return "maptools.workers.none.service";
				case Category.Events: return "maptools.workers.none.events";
				default: return "maptools.workers.none";
			}
		}

		// Counts of species or automaton kinds, in the order first met: "2 Beavers", "1 hauler automaton".
		private sealed class Tally {
			private readonly List<object> _kinds = new List<object>();
			private readonly List<int> _counts = new List<int>();

			public int Count => _kinds.Count;

			public void Add(object kind) {
				if (kind == null) return;
				int at = _kinds.IndexOf(kind);
				if (at < 0) { _kinds.Add(kind); _counts.Add(1); } else _counts[at]++;
			}

			/// <summary>With a building, each species also says what it is good at there.</summary>
			public IEnumerable<string> Phrases(Building building = null) {
				for (int i = 0; i < _kinds.Count; i++) {
					int count = _counts[i];
					switch (_kinds[i]) {
						case RaceModel race:
							string workers = Loc.T("maptools.workers.species_count", new { count, species = race.GetDisplayNameFor(count) });
							string specialty = SpecialtyOf(race, building);
							yield return specialty == null ? workers : workers + ", " + specialty;
							break;
						case AutomatonModel automaton:
							yield return Loc.T("maptools.workers.automatons",
								new { count, name = automaton.displayName.Text });
							break;
					}
				}
			}
		}
	}
}
