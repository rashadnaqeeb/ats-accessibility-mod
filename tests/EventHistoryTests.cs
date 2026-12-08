using System;
using ATSAccessibility.Buffers;
using ATSAccessibility.Events;
using ATSAccessibility.Events.Core;
using ATSAccessibility.Settings;
using Xunit;

namespace ATSAccessibility.Tests {
	/// <summary>The history buffer: where the cursor is as events arrive and as the player steps,
	/// the places it keeps, and its cap.</summary>
	public class EventHistoryTests {
		private readonly EventHistoryBuffer _history = new EventHistoryBuffer();

		[Fact]
		public void The_first_step_back_reads_the_newest_event_and_the_next_the_one_before() {
			_history.Append("one", null);
			_history.Append("two", null);
			_history.Append("three", null);
			_history.MoveToPrevious();
			Assert.Equal("three", _history.CurrentItem);
			_history.MoveToPrevious();
			Assert.Equal("two", _history.CurrentItem);
		}

		[Fact]
		public void After_another_key_the_first_step_either_way_reads_the_newest_event() {
			_history.Append("one", null);
			_history.Append("two", null);
			_history.MoveToPrevious();
			_history.MoveToPrevious();
			_history.Append("three", null);
			_history.EndStepping();
			_history.MoveToNext();
			Assert.Equal("three", _history.CurrentItem);
			_history.EndStepping();
			_history.Append("four", null);
			_history.MoveToPrevious();
			Assert.Equal("four", _history.CurrentItem);
			_history.MoveToPrevious();
			Assert.Equal("three", _history.CurrentItem);
		}

		[Fact]
		public void While_stepping_new_events_do_not_move_the_player() {
			_history.Append("one", new EventPlace(1, 1));
			_history.Append("two", new EventPlace(2, 2));
			_history.MoveToPrevious();
			_history.Append("three", new EventPlace(3, 3));
			Assert.Equal("two", _history.CurrentItem);
			Assert.Equal(new EventPlace(2, 2), _history.JumpPlace);
			_history.MoveToPrevious();
			Assert.Equal("one", _history.CurrentItem);
			_history.MoveToNext();
			_history.MoveToNext();
			Assert.Equal("three", _history.CurrentItem);
			_history.MoveToPrevious();
			_history.EndStepping();
			Assert.Equal(new EventPlace(3, 3), _history.JumpPlace);
		}

		[Fact]
		public void Stepping_past_either_end_stays_on_the_last_line_that_way() {
			_history.Append("one", null);
			_history.Append("two", null);
			_history.MoveToPrevious();
			Assert.False(_history.MoveToNext());
			Assert.Equal("two", _history.CurrentItem);
			_history.MoveToPrevious();
			Assert.False(_history.MoveToPrevious());
			Assert.Equal("one", _history.CurrentItem);
		}

		[Fact]
		public void Each_line_keeps_its_own_place() {
			_history.Append("here", new EventPlace(3, 4));
			_history.Append("nowhere", null);
			_history.MoveToPrevious();
			Assert.Null(_history.CurrentPlace);
			_history.MoveToPrevious();
			Assert.Equal(new EventPlace(3, 4), _history.CurrentPlace);
		}

		[Fact]
		public void Before_reading_the_jump_goes_to_the_newest_event_with_a_place_then_to_the_chosen_line() {
			_history.Append("glade", new EventPlace(5, 5));
			_history.Append("season", null);
			Assert.Equal(new EventPlace(5, 5), _history.JumpPlace);
			_history.MoveToPrevious(); // reads "season": the player's own line now
			Assert.Null(_history.JumpPlace);
			_history.MoveToPrevious();
			Assert.Equal(new EventPlace(5, 5), _history.JumpPlace);
		}

		[Fact]
		public void An_empty_history_has_no_line_and_no_place() {
			Assert.True(_history.IsEmpty);
			Assert.Null(_history.CurrentItem);
			Assert.Null(_history.CurrentPlace);
			Assert.False(_history.MoveToPrevious());
		}

		[Fact]
		public void Only_the_newest_lines_are_kept_and_a_reader_stays_on_their_line() {
			for (int i = 0; i < EventHistoryBuffer.Capacity; i++) _history.Append("line " + i, new EventPlace(i, 0));
			_history.MoveToPrevious();
			_history.MoveToPrevious(); // on "line 198"
			_history.Append("extra", new EventPlace(-1, -1));
			Assert.Equal(EventHistoryBuffer.Capacity, _history.Count);
			Assert.Equal("line " + (EventHistoryBuffer.Capacity - 2), _history.CurrentItem);
			Assert.Equal(new EventPlace(EventHistoryBuffer.Capacity - 2, 0), _history.CurrentPlace);
			_history.MoveToPosition(0);
			Assert.Equal("line 1", _history.CurrentItem);
			Assert.Equal(new EventPlace(1, 0), _history.CurrentPlace);
		}

		[Fact]
		public void Switching_to_the_history_reads_the_newest_line_and_stepping_goes_on_from_there() {
			var buffers = BufferManager.Instance;
			buffers.Reset();
			Tts.Spoken.Clear();
			try {
				buffers.Add(_history);
				buffers.EnableBuffer(EventHistoryBuffer.BufferKey, true);
				_history.Append("one", null);
				_history.Append("two", null);
				BufferControls.PrevItem();
				BufferControls.PrevItem(); // reading "one"
				_history.Append("three", null);
				BufferControls.NextBuffer(); // the only buffer: lands on its newest line
				_history.Append("four", null);
				BufferControls.PrevItem(); // from "three", the line read
				BufferControls.NextItem();
				BufferControls.NextItem();
				Assert.Equal(new[] {
					"! two", "! one", "! common.buffers.current(events.history three)", "! two", "! three", "! four",
				}, Tts.Spoken);
			} finally {
				buffers.Reset();
				Tts.Spoken.Clear();
			}
		}

		[Fact]
		public void The_line_read_on_switching_is_not_read_again_by_the_first_step_back() {
			var buffers = BufferManager.Instance;
			buffers.Reset();
			Tts.Spoken.Clear();
			try {
				buffers.Add(_history);
				buffers.EnableBuffer(EventHistoryBuffer.BufferKey, true);
				_history.Append("one", null);
				_history.Append("two", null);
				BufferControls.NextBuffer();
				BufferControls.PrevItem();
				Assert.Equal(new[] { "! common.buffers.current(events.history two)", "! one" }, Tts.Spoken);
			} finally {
				buffers.Reset();
				Tts.Spoken.Clear();
			}
		}

		[Fact]
		public void Reset_empties_it_and_starts_over() {
			_history.Append("one", new EventPlace(1, 1));
			_history.MoveToPrevious();
			_history.Reset();
			Assert.True(_history.IsEmpty);
			_history.Append("two", null);
			_history.MoveToPrevious();
			Assert.Equal("two", _history.CurrentItem);
			Assert.Null(_history.CurrentPlace);
		}
	}

	/// <summary>The events' switches in the settings tree.</summary>
	public class EventSettingsTests: IDisposable {
		public EventSettingsTests() => ModSettings.Reset();
		public void Dispose() => ModSettings.Reset();

		[Fact]
		public void An_event_gets_one_switch_at_its_group_and_key_with_its_default() {
			var on = EventSettings.Add(new EventDef("season", "time", "events.setting.season"));
			var off = EventSettings.Add(new EventDef("blight_cyst", "threats", "events.setting.blight_cyst", defaultOn: false));
			ModSettings.Reindex();
			Assert.True(on.Value);
			Assert.False(off.Value);
			Assert.Equal("events.time.season.enabled", on.FullPath);
			Assert.Same(off, ModSettings.GetSetting<BoolSetting>("events.threats.blight_cyst.enabled"));
		}

		[Fact]
		public void Groups_are_listed_in_the_fixed_order_whatever_order_events_register_in() {
			EventSettings.Add(new EventDef("alerts", "game", "label"));
			EventSettings.Add(new EventDef("mine", "another_area", "label"));
			EventSettings.Add(new EventDef("season", "time", "label"));
			var root = ModSettings.GetCategory(EventSettings.RootKey);
			var time = root.Get<CategorySetting>("time");
			var game = root.Get<CategorySetting>("game");
			var other = root.Get<CategorySetting>("another_area");
			Assert.True(time.SortPriority < game.SortPriority);
			Assert.True(game.SortPriority < other.SortPriority);
		}

		[Fact]
		public void An_event_can_have_a_further_setting_beside_its_switch() {
			var def = new EventDef("glade", "glades", "label");
			EventSettings.Add(def);
			var contents = EventSettings.AddOption(def, new BoolSetting("contents", "label", true, "label"));
			ModSettings.Reindex();
			Assert.Same(contents, ModSettings.GetSetting<BoolSetting>("events.glades.glade.contents"));
		}

		[Fact]
		public void The_same_event_twice_is_refused() {
			EventSettings.Add(new EventDef("season", "time", "label"));
			Assert.Throws<InvalidOperationException>(() => EventSettings.Add(new EventDef("season", "time", "label")));
		}
	}
}
