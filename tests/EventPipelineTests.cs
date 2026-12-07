using System.Collections.Generic;
using ATSAccessibility.Events.Core;
using Xunit;

namespace ATSAccessibility.Tests {
	/// <summary>The event pipeline's rules: switches, batching, collapsing, order, repeats, and
	/// what goes to speech and what to the history.</summary>
	public class EventPipelineTests {
		private readonly List<string> _spoken = new List<string>();
		private readonly List<KeyValuePair<string, EventPlace?>> _kept = new List<KeyValuePair<string, EventPlace?>>();
		private readonly HashSet<string> _off = new HashSet<string>();
		private readonly EventPipeline _pipeline;

		private static readonly EventDef Glade = new EventDef("glade", "glades", "label");
		private static readonly EventDef Lost = new EventDef("villager_lost", "villagers", "label", priority: -10);
		private static readonly EventDef Good = new EventDef("good", "progress", "label", priority: 20);
		private static readonly EventDef Alert = new EventDef("alerts", "game", "label", priority: 10, repeatSeconds: 60);

		public EventPipelineTests() {
			_pipeline = new EventPipeline {
				Enabled = def => !_off.Contains(def.Key),
				Speak = _spoken.Add,
				Record = (text, place) => _kept.Add(new KeyValuePair<string, EventPlace?>(text, place)),
			};
		}

		private void Raise(EventDef def, string text, double now, EventPlace? place = null)
			=> _pipeline.Raise(new EventLine(def, text) { Place = place }, now);

		[Fact]
		public void A_line_waits_for_the_batch_window_then_is_spoken_and_kept() {
			Raise(Glade, "Glade revealed", 10);
			_pipeline.Tick(10.1);
			Assert.Empty(_spoken);
			_pipeline.Tick(10 + EventPipeline.BatchSeconds);
			Assert.Equal(new[] { "Glade revealed" }, _spoken);
			Assert.Equal("Glade revealed", Assert.Single(_kept).Key);
			Assert.Equal(0, _pipeline.PendingCount);
		}

		[Fact]
		public void The_window_runs_from_the_first_line_and_later_lines_do_not_extend_it() {
			Raise(Glade, "one", 10);
			Raise(Glade, "two", 10.2);
			_pipeline.Tick(10.26);
			Assert.Equal(new[] { "one", "two" }, _spoken);
		}

		[Fact]
		public void An_event_switched_off_is_neither_spoken_nor_kept() {
			_off.Add("glade");
			Assert.False(_pipeline.Raise(new EventLine(Glade, "Glade revealed"), 0));
			Assert.True(_pipeline.Raise(new EventLine(Good, "kept"), 0));
			_pipeline.Flush(1);
			Assert.Equal(new[] { "kept" }, _spoken);
			Assert.Single(_kept);
		}

		[Fact]
		public void The_switch_is_read_when_the_line_is_raised() {
			Raise(Glade, "before", 0);
			_off.Add("glade");
			Raise(Glade, "after", 0);
			_pipeline.Flush(1);
			Assert.Equal(new[] { "before" }, _spoken);
		}

		[Fact]
		public void Identical_lines_of_one_event_become_one_with_a_count_and_the_first_place() {
			Raise(Glade, "Glade revealed", 0);
			Raise(Glade, "Glade revealed", 0, new EventPlace(4, 5));
			Raise(Glade, "Glade revealed", 0, new EventPlace(9, 9));
			_pipeline.Flush(1);
			Assert.Equal(new[] { "Glade revealed x3" }, _spoken);
			var kept = Assert.Single(_kept);
			Assert.Equal("Glade revealed x3", kept.Key);
			Assert.Equal(new EventPlace(4, 5), kept.Value);
		}

		[Fact]
		public void The_same_text_from_two_events_is_not_collapsed() {
			Raise(Glade, "same", 0);
			Raise(Good, "same", 0);
			_pipeline.Flush(1);
			Assert.Equal(new[] { "same", "same" }, _spoken);
		}

		[Fact]
		public void Lines_are_ordered_by_priority_then_by_arrival() {
			Raise(Good, "good", 0);
			Raise(Glade, "glade one", 0);
			Raise(Alert, "alert", 0);
			Raise(Lost, "villager", 0);
			Raise(Glade, "glade two", 0);
			_pipeline.Flush(1);
			Assert.Equal(new[] { "villager", "glade one", "glade two", "alert", "good" }, _spoken);
		}

		[Fact]
		public void A_repeat_within_the_events_repeat_time_is_dropped() {
			Raise(Alert, "Low food", 0);
			_pipeline.Flush(0);
			Raise(Alert, "Low food", 30);
			_pipeline.Flush(30);
			Raise(Alert, "Low fuel", 31);
			_pipeline.Flush(31);
			Raise(Alert, "Low food", 61);
			_pipeline.Flush(61);
			Assert.Equal(new[] { "Low food", "Low fuel", "Low food" }, _spoken);
			Assert.Equal(3, _kept.Count);
		}

		[Fact]
		public void The_repeat_time_is_per_place() {
			Raise(Alert, "Camp: nothing in range", 0, new EventPlace(1, 1));
			_pipeline.Flush(0);
			Raise(Alert, "Camp: nothing in range", 30, new EventPlace(8, 8));
			Raise(Alert, "Camp: nothing in range", 30.1, new EventPlace(1, 1));
			_pipeline.Flush(31);
			Assert.Equal(2, _spoken.Count);
			Assert.Equal(new EventPlace(8, 8), _kept[1].Value);
		}

		[Fact]
		public void An_event_without_a_repeat_time_repeats_freely() {
			Raise(Glade, "Glade revealed", 0);
			_pipeline.Flush(0);
			Raise(Glade, "Glade revealed", 1);
			_pipeline.Flush(1);
			Assert.Equal(2, _spoken.Count);
		}

		[Fact]
		public void A_silent_line_is_kept_and_not_spoken_and_an_unrecorded_one_the_reverse() {
			_pipeline.Raise(new EventLine(Alert, "Low food") { Silent = true, Place = new EventPlace(1, 2) }, 0);
			_pipeline.Raise(new EventLine(Alert, "Alerts: Low food, Low fuel") { Unrecorded = true }, 0);
			_pipeline.Flush(1);
			Assert.Equal(new[] { "Alerts: Low food, Low fuel" }, _spoken);
			Assert.Equal("Low food", Assert.Single(_kept).Key);
		}

		[Fact]
		public void The_detail_goes_to_the_history_only() {
			_pipeline.Raise(new EventLine(Alert, "Roads flooded") { Detail = "All roads were washed away" }, 0);
			_pipeline.Flush(1);
			Assert.Equal(new[] { "Roads flooded" }, _spoken);
			Assert.Equal("Roads flooded. All roads were washed away", Assert.Single(_kept).Key);
		}

		[Fact]
		public void Clear_drops_what_is_waiting_and_forgets_repeats() {
			Raise(Alert, "Low food", 0);
			_pipeline.Flush(0);
			Raise(Alert, "pending", 1);
			_pipeline.Clear();
			_pipeline.Flush(2);
			Raise(Alert, "Low food", 3);
			_pipeline.Flush(3);
			Assert.Equal(new[] { "Low food", "Low food" }, _spoken);
		}

		[Fact]
		public void Dropping_what_waits_keeps_the_repeat_memory() {
			Raise(Alert, "Low food", 0);
			_pipeline.Flush(0);
			Raise(Glade, "waiting", 1);
			_pipeline.DropPending();
			Raise(Alert, "Low food", 2);
			_pipeline.Flush(2);
			Assert.Equal(new[] { "Low food" }, _spoken);
		}

		[Fact]
		public void A_waiting_line_can_still_be_reworded() {
			var line = new EventLine(Glade, "Glade revealed");
			_pipeline.Raise(line, 0);
			line.Text = "Paused: Glade revealed";
			_pipeline.Flush(1);
			Assert.Equal(new[] { "Paused: Glade revealed" }, _spoken);
			Assert.Equal("Paused: Glade revealed", Assert.Single(_kept).Key);
		}

		[Fact]
		public void Empty_lines_are_ignored() {
			Raise(Glade, "", 0);
			Raise(Glade, null, 0);
			_pipeline.Raise(null, 0);
			_pipeline.Flush(1);
			Assert.Empty(_spoken);
		}
	}
}
