using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.Localization;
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
			var items = GladeContents.Of(glades);
			var parts = new List<string>();
			// What the player must react to first: glade events, worst first, then the buildings
			// standing in the glade. The short line stops there.
			parts.AddRange(items.Where(item => item.Kind == GladeContents.Relic)
				.OrderByDescending(item => item.Danger).Select(item => item.Text));
			if (full) {
				foreach (string kind in new[] { GladeContents.Building, GladeContents.Deposit, GladeContents.Ore,
					GladeContents.Spring, GladeContents.Lake, GladeContents.Grass })
					parts.AddRange(items.Where(item => item.Kind == kind).Select(item => item.Text));
				// What the glade granted at once. The game's news of it says it best; a reward
				// that published none is named.
				if (news.Count == 0)
					parts.AddRange(items.Where(item => item.Kind == GladeContents.Reward).Select(item => item.Text));
			}
			string text = parts.Count == 0 ? header : SettlementEvents.WithDetail(header, string.Join(", ", parts));
			if (news.Count > 0) text = Loc.T("events.glade.then", new { text, news = string.Join(". ", news) });
			return text;
		}

		// "Dangerous glade revealed", "Glade revealed", or "3 glades revealed, 1 dangerous".
		private static string Header(List<GladeState> glades) {
			var dangers = glades.Select(GameMB.GladesService.GetDangerLevel).ToList();
			if (glades.Count == 1) {
				var danger = dangers[0];
				return Loc.T(danger >= DangerLevel.Forbidden ? "events.glade.revealed.forbidden"
					: danger >= DangerLevel.Dangerous ? "events.glade.revealed.dangerous"
					: "events.glade.revealed");
			}
			string text = Plurals.Text("events.glades.revealed", glades.Count, new { count = glades.Count });
			var worse = dangers.Where(d => d >= DangerLevel.Dangerous).GroupBy(d => d).OrderByDescending(g => g.Key)
				.Select(g => Plurals.Text(g.Key >= DangerLevel.Forbidden ? "events.glades.forbidden" : "events.glades.dangerous",
					g.Count(), new { count = g.Count() })).ToList();
			return worse.Count == 0 ? text : Loc.T("events.list_after", new { text, list = string.Join(", ", worse) });
		}

		// The most dangerous glade's middle: where the player most needs to go.
		private static Vector2Int? Place(List<GladeState> glades) {
			var glade = glades.OrderByDescending(GameMB.GladesService.GetDangerLevel).FirstOrDefault();
			return glade == null ? (Vector2Int?)null : GameMB.GladesService.GetCenterField(glade);
		}
	}
}
