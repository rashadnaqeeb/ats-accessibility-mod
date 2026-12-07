using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.MapObjects;
using Eremite.MapObjects.UI;
using Eremite.Model;
using Eremite.Model.State;
using UnityEngine;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// The glades still under fog, by the danger their marker shows, and the places some effects
	/// reveal inside them (fertile soil, a spring, a relic). A glade is placed on its tile nearest
	/// the cursor. With glade information, a glade's name is followed by what it holds, as the
	/// cursor reads it, and always by how many trees must be cut to reach it.
	///
	/// Also: the relics the game points at under the fog (an order or a building's perk highlights
	/// them), the relics of a running reward chase with the time left, and, in the sealed biome, the
	/// glades every discovered guidepost points at.
	/// </summary>
	internal sealed class GladesBackend: IScanBackend {
		public const string Small = "small";
		public const string Dangerous = "dangerous";
		public const string Forbidden = "forbidden";
		public const string Markers = "markers";
		public const string Highlighted = "highlighted";
		public const string Chase = "chase";
		public const string Seal = "seal";

		public string Name => "settlement.glades";

		/// <summary>Forgets the game objects held between key presses. Call on dispose.</summary>
		public static void Reset() {
			_indicators = null;
			_indicatorsFrame = -1;
			_depths = null;
			_depthFrame = -1;
			_seal = null;
			_sealFrame = -1;
		}

		private static bool Hidden(GladeState glade)
			=> glade != null && !glade.wasDiscovered && glade.fields != null && glade.fields.Count > 0
				&& GameMB.GladesService.Glades.Contains(glade);

		// The glade's danger as a subcategory, or "all" while the player cannot tell (the marker
		// shows a question mark).
		private static string SubOf(GladeState glade) {
			if (!GameMB.EffectsService.DangerousGladeInfo.Value) return ScanTaxonomy.All;
			var level = GameMB.GladesService.GetDangerLevel(glade);
			return level >= DangerLevel.Forbidden ? Forbidden : level >= DangerLevel.Dangerous ? Dangerous : Small;
		}

		private static string LevelName(string sub) {
			switch (sub) {
				case Small: return Loc.T("scanner.settlement.glade.small");
				case Dangerous: return Loc.T("scanner.settlement.glade.dangerous");
				case Forbidden: return Loc.T("scanner.settlement.glade.forbidden");
				default: return Loc.T("scanner.settlement.glade.unknown");
			}
		}

		private static string RelicName(GladeObjectState relic) => MB.Settings.GetRelic(relic.name).displayName.Text;

		// The handles of the three new kinds of entry. A glade by danger carries the GladeState
		// itself, a marker its kind as a string.
		private sealed class HighlightedRelic { public GladeObjectState Relic; }
		private sealed class ChaseRelic { public GladeState Glade; public GladeRelicState Relic; }
		private sealed class SealCandidate { public GladeState Glade; }

		public IEnumerable<ScanEntry> Scan() {
			var cursor = SettlementScan.CursorField;
			foreach (var glade in GameMB.GladesService.Glades) {
				if (!Hidden(glade)) continue;
				string sub = SubOf(glade);
				var first = glade.fields[0];
				yield return new ScanEntry {
					Backend = this,
					Data = glade,
					Position = SettlementScan.Pos(SettlementScan.Nearest(glade.fields, cursor)),
					Category = SettlementScanner.Glades,
					Subcategory = sub,
					ItemName = LevelName(sub),
					Key = "glade:" + first.x + ":" + first.y,
				};
			}

			// The places effects reveal under the fog. Only those still under it: a revealed glade
			// shows the thing itself.
			var fog = SettlementScan.Fog;
			var effects = GameMB.StateService.Effects;
			foreach (var entry in MarkerEntries(effects.revealedGrassLocations, "grass", Loc.T("map.glade.marker.grass"), fog)) yield return entry;
			foreach (var entry in MarkerEntries(effects.revealedSpringsLocations, "spring", Loc.T("map.glade.marker.spring"), fog)) yield return entry;
			foreach (var entry in MarkerEntries(effects.revealedRelicsByTagLocations, "relic", Loc.T("map.glade.marker.relic"), fog)) yield return entry;

			// Relics the game points at, still under the fog.
			var indicators = Indicators;
			if (indicators != null) {
				foreach (var relic in indicators.shown.Keys) {
					if (relic == null || !fog.Contains(relic.field)) continue;
					yield return new ScanEntry {
						Backend = this,
						Data = new HighlightedRelic { Relic = relic },
						Position = SettlementScan.Pos(relic.field),
						Category = SettlementScanner.Glades,
						Subcategory = Highlighted,
						ItemName = RelicName(relic),
						Key = "highlight:" + relic.name + ":" + relic.field.x + ":" + relic.field.y,
					};
				}
			}

			// The relics of a reward chase still running.
			foreach (var glade in GameMB.GladesService.Glades) {
				if (!ChaseRunning(glade) || glade.relics == null) continue;
				foreach (var relic in glade.relics) {
					if (relic == null || !relic.isRewardChase) continue;
					yield return new ScanEntry {
						Backend = this,
						Data = new ChaseRelic { Glade = glade, Relic = relic },
						Position = SettlementScan.Pos(relic.field),
						Category = SettlementScanner.Glades,
						Subcategory = Chase,
						ItemName = RelicName(relic),
						Key = "chase:" + relic.name + ":" + relic.field.x + ":" + relic.field.y,
					};
				}
			}

			// The glades the guideposts point at.
			foreach (var glade in SealCandidates) {
				if (!Hidden(glade)) continue;
				var first = glade.fields[0];
				yield return new ScanEntry {
					Backend = this,
					Data = new SealCandidate { Glade = glade },
					Position = SettlementScan.Pos(SettlementScan.Nearest(glade.fields, cursor)),
					Category = SettlementScanner.Glades,
					Subcategory = Seal,
					ItemName = Loc.T("scanner.settlement.glade.seal_candidate"),
					Key = "seal:" + first.x + ":" + first.y,
				};
			}
		}

		private IEnumerable<ScanEntry> MarkerEntries(List<Vector2Int> places, string kind, string name, HashSet<Vector2Int> fog) {
			if (places == null) yield break;
			foreach (var place in places) {
				if (!fog.Contains(place)) continue;
				yield return new ScanEntry {
					Backend = this,
					Data = kind,
					Position = SettlementScan.Pos(place),
					Category = SettlementScanner.Glades,
					Subcategory = Markers,
					ItemName = name,
					Key = "marker:" + kind + ":" + place.x + ":" + place.y,
				};
			}
		}

		public bool Validate(ScanEntry entry, ScanPos? cursor) {
			switch (entry.Data) {
				case GladeState glade:
					if (!Hidden(glade) || SubOf(glade) != entry.Subcategory) return false;
					MoveToNearest(entry, glade, cursor);
					return true;
				case HighlightedRelic highlighted: {
					var indicators = Indicators;
					return indicators != null && indicators.shown.ContainsKey(highlighted.Relic)
						&& SettlementScan.Fog.Contains(highlighted.Relic.field);
				}
				case ChaseRelic chase:
					return ChaseRunning(chase.Glade) && chase.Glade.relics != null && chase.Glade.relics.Contains(chase.Relic);
				case SealCandidate candidate:
					if (!Hidden(candidate.Glade) || !SealCandidates.Contains(candidate.Glade)) return false;
					MoveToNearest(entry, candidate.Glade, cursor);
					return true;
				default:
					return SettlementScan.Fog.Contains(SettlementScan.Field(entry.Position)); // a marker
			}
		}

		private static void MoveToNearest(ScanEntry entry, GladeState glade, ScanPos? cursor) {
			var from = cursor != null ? SettlementScan.Field(cursor.Value) : SettlementScan.Field(entry.Position);
			entry.Position = SettlementScan.Pos(SettlementScan.Nearest(glade.fields, from));
		}

		public string FormatName(ScanEntry entry) {
			if (entry.Data is ChaseRelic chase) {
				// The game's own countdown text, as the chase's progress bar shows it.
				float left = chase.Glade.rewardChaseEnd - GameMB.GameTime;
				return Loc.T("scanner.settlement.glade.chase", new { relic = RelicName(chase.Relic), time = MB.RichTextService.GetMinSecTimer(left) });
			}
			if (!(entry.Data is GladeState glade)) return entry.ItemName;
			string name = LevelName(entry.Subcategory);
			if (GameMB.EffectsService.GladeInfo.Value)
				name = Loc.T("map.glade.with_contents", new { glade = name, contents = TileReadout.GladeContents(glade) });
			int depth = Depth(glade);
			if (depth <= 0) return name;
			return Loc.T(depth == 1 ? "scanner.settlement.glade.deep.one" : "scanner.settlement.glade.deep.many", new { glade = name, count = depth });
		}

		// ---- Highlighted relics ----

		// The game's indicators over highlighted relics. Nothing in the game holds the controller, so
		// it is found once and kept; found again (at most once a frame) when it is gone, as it is
		// with every new settlement.
		private static RelicsIndicatorsController _indicators;
		private static int _indicatorsFrame = -1;

		private static RelicsIndicatorsController Indicators {
			get {
				if (_indicators == null && _indicatorsFrame != Time.frameCount) {
					_indicatorsFrame = Time.frameCount;
					_indicators = Object.FindObjectOfType<RelicsIndicatorsController>();
				}
				return _indicators;
			}
		}

		// ---- Reward chases ----

		private static bool ChaseRunning(GladeState glade)
			=> glade != null && glade.hasRewardChase && glade.rewardChaseEnd - GameMB.GameTime > 0f;

		// ---- Depth ----

		private const int MaxDepth = 50;

		private static readonly Vector2Int[] Directions4 = { Vector2Int.left, Vector2Int.right, Vector2Int.down, Vector2Int.up };

		private static Dictionary<GladeState, int> _depths;
		private static int _depthFrame = -1;

		/// <summary>How many trees must be cut to reach the glade, or 0 when no path was found.
		/// Worked out for every glade at once, at most once a frame, and only when asked.</summary>
		private static int Depth(GladeState glade) {
			if (_depths == null || _depthFrame != Time.frameCount) {
				_depths = ComputeDepths();
				_depthFrame = Time.frameCount;
			}
			return _depths.TryGetValue(glade, out int depth) ? depth : 0;
		}

		private static bool IsAvailable(NaturalResource tree)
			=> tree != null && tree.State != null && tree.State.isAvailable;

		// A tree that cannot be cut yet: it has to be reached through others.
		private static bool IsBlocked(Dictionary<Vector2Int, NaturalResource> trees, Vector2Int tile)
			=> trees.TryGetValue(tile, out var tree) && !IsAvailable(tree);

		/// <summary>
		/// A tree that can be cut now and touches a glade (one of four straight neighbours) gives 1.
		/// Otherwise a breadth-first search from those trees through trees that cannot be cut yet:
		/// a tree at depth D touching a glade gives D. Gives up beyond 50.
		/// </summary>
		private static Dictionary<GladeState, int> ComputeDepths() {
			var result = new Dictionary<GladeState, int>();
			var tileToGlade = new Dictionary<Vector2Int, GladeState>();
			int remaining = 0;
			foreach (var glade in GameMB.GladesService.Glades) {
				if (glade == null || glade.wasDiscovered || glade.fields == null || glade.fields.Count == 0) continue;
				remaining++;
				foreach (var field in glade.fields) tileToGlade[field] = glade;
			}
			if (remaining == 0) return result;

			var trees = GameMB.ResourcesService.NaturalResources;
			if (trees.Count == 0) return result;

			// The trees that can be cut now: those touching a glade give 1, and those touching a tree
			// that cannot be cut yet start the search.
			var visited = new HashSet<Vector2Int>();
			var queue = new Queue<KeyValuePair<Vector2Int, int>>();
			foreach (var pair in trees) {
				if (!IsAvailable(pair.Value)) continue;
				var tile = pair.Key;
				bool frontier = false;
				foreach (var step in Directions4) {
					var neighbour = tile + step;
					if (tileToGlade.TryGetValue(neighbour, out var glade)) {
						if (!result.ContainsKey(glade)) {
							result[glade] = 1;
							if (--remaining == 0) return result;
						}
						frontier = true;
					} else if (IsBlocked(trees, neighbour)) {
						frontier = true;
					}
				}
				if (!frontier) continue;
				visited.Add(tile);
				// 2: the tree that can be cut now, and this one.
				foreach (var step in Directions4) {
					var neighbour = tile + step;
					if (IsBlocked(trees, neighbour) && visited.Add(neighbour)) queue.Enqueue(new KeyValuePair<Vector2Int, int>(neighbour, 2));
				}
			}

			while (queue.Count > 0 && remaining > 0) {
				var item = queue.Dequeue();
				var tile = item.Key;
				int depth = item.Value;
				foreach (var step in Directions4) {
					if (tileToGlade.TryGetValue(tile + step, out var glade) && !result.ContainsKey(glade)) {
						result[glade] = depth;
						if (--remaining == 0) return result;
					}
				}
				if (depth >= MaxDepth) continue;
				foreach (var step in Directions4) {
					var neighbour = tile + step;
					if (IsBlocked(trees, neighbour) && visited.Add(neighbour)) queue.Enqueue(new KeyValuePair<Vector2Int, int>(neighbour, depth + 1));
				}
			}
			return result;
		}

		// ---- Seal candidates ----

		private static HashSet<GladeState> _seal;
		private static int _sealFrame = -1;

		/// <summary>The unrevealed glades every discovered guidepost points at, in the sealed biome.
		/// Worked out at most once a frame.</summary>
		private static HashSet<GladeState> SealCandidates {
			get {
				if (_seal == null || _sealFrame != Time.frameCount) {
					_seal = ComputeSealCandidates();
					_sealFrame = Time.frameCount;
				}
				return _seal;
			}
		}

		/// <summary>
		/// Each guidepost gives a ray from its tile to the seal's centre, the point the game turns
		/// the guidepost towards (<c>SealGuidepostView.GetCenter</c>). A glade is a candidate when it
		/// lies ahead along every ray and every ray passes its mean tile within its rough radius
		/// (as if it were round) plus 5 tiles.
		/// </summary>
		private static HashSet<GladeState> ComputeSealCandidates() {
			var result = new HashSet<GladeState>();
			if (!GameMB.GameSealService.IsSealedBiome()) return result;

			// The seal itself once found, else where the game will put it: the guidepost's own choice.
			var target = default(Vector2Int);
			bool found = false;
			foreach (var seal in GameMB.BuildingsService.Seals.Values) {
				if (seal == null) continue;
				target = seal.Field;
				found = true;
				break;
			}
			if (!found) target = GameMB.GameSealService.GetSealField();
			if (target == default) return result;

			var difficulty = GameMB.BiomeService.Difficulty;
			var sealModel = difficulty != null ? difficulty.inGameSeal : null;
			if (sealModel == null || sealModel.size == default) return result;
			float centreX = target.x + sealModel.size.x / 2f;
			float centreY = target.y + sealModel.size.y / 2f;

			var rays = new List<Vector4>(); // origin x, origin y, direction x, direction y
			foreach (var decoration in GameMB.BuildingsService.Decorations.Values) {
				if (decoration == null || !(decoration.view is SealGuidepostView)) continue;
				var stone = decoration.Field;
				if (stone.x < 0 || stone.y < 0) continue;
				float dx = centreX - stone.x;
				float dy = centreY - stone.y;
				float length = Mathf.Sqrt(dx * dx + dy * dy);
				if (length < 0.1f) continue;
				rays.Add(new Vector4(stone.x, stone.y, dx / length, dy / length));
			}
			if (rays.Count == 0) return result;

			foreach (var glade in GameMB.GladesService.Glades) {
				if (glade == null || glade.wasDiscovered || glade.fields == null || glade.fields.Count == 0) continue;
				float sumX = 0, sumY = 0;
				foreach (var field in glade.fields) {
					sumX += field.x;
					sumY += field.y;
				}
				float gladeX = sumX / glade.fields.Count;
				float gladeY = sumY / glade.fields.Count;
				float threshold = Mathf.Sqrt(glade.fields.Count / Mathf.PI) + 5f;

				bool candidate = true;
				foreach (var ray in rays) {
					float toX = gladeX - ray.x;
					float toY = gladeY - ray.y;
					float forward = toX * ray.z + toY * ray.w;
					if (forward <= 0f) { candidate = false; break; }
					float across = Mathf.Abs(toX * ray.w - toY * ray.z);
					if (across > threshold) { candidate = false; break; }
				}
				if (candidate) result.Add(glade);
			}
			return result;
		}
	}
}
