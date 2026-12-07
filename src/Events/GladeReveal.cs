using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.Settings;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings;
using Eremite.MapObjects;
using Eremite.Model;
using Eremite.Model.State;
using UnityEngine;

namespace ATSAccessibility.Events {
	/// <summary>
	/// A glade opened: one line saying what has just come into view, after the reveal announcer
	/// of the Civ V mod. A sighted player sees the fog lift and the glade's contents appear; this
	/// says them, in the game's own names, the same kind grouped with a count:
	/// <list type="number">
	/// <item>the glade and its danger, or how many glades opened together;</item>
	/// <item>what the player must react to: glade events (worst first) and the buildings standing
	/// in the glade (ruins and the like);</item>
	/// <item>then, unless the player chose the short line: gathering deposits, ore, springs,
	/// ponds, fertile soil;</item>
	/// <item>then what the glade granted at once, in the words of the game's news of it.</item>
	/// </list>
	///
	/// Coalescing: one tree can open several glades at once (the reveal spreads to every glade
	/// that touches), and an effect can open many. Every glade opened until no other has followed
	/// for a few frames is one line, with the contents of all of them together.
	///
	/// One moment, one line: the news the game publishes in a frame a glade opened in (its
	/// autopause notice, the goods a reward granted) is part of this line, not a line of its own.
	/// </summary>
	internal static class GladeReveal {
		// Frames without a further glade before the line is built.
		private const int QuietFrames = 3;

		public static void Register() {
			var def = GameEvents.Settlement("glade", "glades", "events.setting.glade", Hook);
			_contents = EventSettings.AddOption(def, new BoolSetting("contents", "events.setting.glade.contents", true, "events.setting.glade.contents"));
		}

		private static BoolSetting _contents;

		private static void Hook(EventScope e) {
			var opened = new List<GladeState>();
			int lastFrame = -1;
			e.On(GameMB.GladesService.OnGladeRevealed, glade => {
				if (glade == null || !GameMB.GladesService.IsNotInitialGlade(glade)) return;
				if (!e.Enabled || e.Starting || e.Quiet) return;
				GameFeeds.ClaimThisFrame();
				lastFrame = Time.frameCount;
				if (opened.Count == 0) e.Defer(() => Wait(e, opened, () => lastFrame));
				opened.Add(glade);
			});
		}

		// Wait until no glade has opened for a few frames, then say them all.
		private static void Wait(EventScope e, List<GladeState> opened, System.Func<int> lastFrame) {
			if (Time.frameCount - lastFrame() < QuietFrames) {
				e.Defer(() => Wait(e, opened, lastFrame));
				return;
			}
			var glades = opened.ToList();
			opened.Clear();
			var news = new List<string>();
			bool paused = GameFeeds.TakeClaimed(news);
			string text = Line(glades, _contents == null || _contents.Value, news);
			if (paused) text = GameFeeds.PausedLine(text);
			e.Say(text, Place(glades));
		}

		private static string Line(List<GladeState> glades, bool full, List<string> news) {
			var header = Header(glades);
			var parts = new List<string>();
			var settings = MB.Settings;

			// Glade events, worst first; one the game has blocked is not there.
			var relics = glades.SelectMany(glade => glade.relics ?? new List<GladeRelicState>())
				.Where(relic => !relic.blocked)
				.Select(relic => settings.GetRelic(relic.name)).Where(model => model != null).ToList();
			foreach (var group in relics.GroupBy(model => model).OrderByDescending(group => group.Key.dangerLevel))
				parts.Add(EventSettings.Counted(group.Count(), group.Key.displayName.Text));
			Add(parts, glades.SelectMany(glade => glade.buildings ?? new List<GladeObjectState>()).Select(b => b.name),
				name => settings.GetBuilding(name)?.displayName.Text);

			if (full) {
				Add(parts, glades.SelectMany(glade => glade.deposits ?? new List<ResourceDepositState>()).Select(d => d.model),
					name => settings.GetResourceDeposit(name)?.displayName.Text);
				Add(parts, glades.SelectMany(glade => glade.ore ?? new List<OreState>()).Select(o => o.model),
					name => settings.GetOre(name)?.displayName.Text);
				Add(parts, glades.SelectMany(glade => glade.springs ?? new List<SpringState>()).Select(s => s.model),
					name => settings.GetSpring(name)?.displayName.Text);
				Add(parts, glades.SelectMany(glade => glade.lakes ?? new List<LakeState>()).Select(l => l.model),
					name => settings.GetLake(name)?.displayName.Text);
				int grass = glades.Sum(Grass);
				if (grass > 0) parts.Add(EventSettings.Counted(grass, GameData.Text("GameUI_GladeTooltip_Grass")));
				// What the glade granted at once. The game's news of it says it best; a reward
				// that published none is named.
				if (news.Count == 0)
					Add(parts, glades.SelectMany(glade => glade.rewards ?? new List<GladeObjectState>()).Select(r => r.name),
						name => GameMB.GameModelService.GetEffect(name)?.DisplayName);
			}

			string text = parts.Count == 0 ? header : SettlementEvents.WithDetail(header, string.Join(", ", parts));
			if (news.Count > 0) text = Loc.T("events.glade.then", new { text, news = string.Join(". ", news) });
			return text;
		}

		// "Dangerous glade revealed", "Glade revealed", or "3 glades revealed, 1 Dangerous".
		private static string Header(List<GladeState> glades) {
			var dangers = glades.Select(GameMB.GladesService.GetDangerLevel).ToList();
			if (glades.Count == 1) {
				var danger = dangers[0];
				return danger >= DangerLevel.Dangerous
					? Loc.T("events.glade.revealed.danger", new { danger = danger.Localize() })
					: Loc.T("events.glade.revealed");
			}
			string text = Loc.T("events.glades.revealed", new { count = glades.Count });
			var worse = dangers.Where(d => d >= DangerLevel.Dangerous).GroupBy(d => d).OrderByDescending(g => g.Key)
				.Select(g => Loc.T("events.count_of", new { count = g.Count(), name = g.Key.Localize() })).ToList();
			return worse.Count == 0 ? text : Loc.T("events.list_after", new { text, list = string.Join(", ", worse) });
		}

		// The same name grouped, in order of first appearance.
		private static void Add(List<string> parts, IEnumerable<string> names, System.Func<string, string> display) {
			var tally = new List<KeyValuePair<string, int>>();
			foreach (string name in names) {
				string shown = string.IsNullOrEmpty(name) ? null : display(name);
				if (string.IsNullOrEmpty(shown)) continue;
				int at = tally.FindIndex(entry => entry.Key == shown);
				if (at < 0) tally.Add(new KeyValuePair<string, int>(shown, 1));
				else tally[at] = new KeyValuePair<string, int>(shown, tally[at].Value + 1);
			}
			foreach (var entry in tally) parts.Add(EventSettings.Counted(entry.Value, entry.Key));
		}

		// Fertile soil: the glade's tiles of grass, which the game counts in its own glade tooltip.
		private static int Grass(GladeState glade) {
			int count = 0;
			if (glade.fields == null) return 0;
			foreach (var position in glade.fields) {
				var field = GameMB.MapService.GetField(position);
				if (field != null && field.Type == FieldType.Grass) count++;
			}
			return count;
		}

		// The most dangerous glade's middle: where the player most needs to go.
		private static Vector2Int? Place(List<GladeState> glades) {
			var glade = glades.OrderByDescending(GameMB.GladesService.GetDangerLevel).FirstOrDefault();
			return glade == null ? (Vector2Int?)null : GameMB.GladesService.GetCenterField(glade);
		}
	}
}
