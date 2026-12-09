using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Editing;
using System;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

public sealed class EditCommandHistoryTests
{
    [Fact]
    public void Empty_history_reports_no_steps_and_a_cursor_before_the_first_step()
    {
        EditCommandHistory history = new();

        Assert.Equal(0, history.StepCount);
        Assert.Equal(0, history.CurrentIndex);
        Assert.Equal(0, history.UndoCount);
        Assert.Equal(0, history.RedoCount);
        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
        Assert.Empty(history.StepNames);
    }

    [Fact]
    public void Record_appends_one_step_and_moves_the_cursor_after_it()
    {
        EditCommandHistory history = new();

        history.Record(new FakeCommand("place"));

        Assert.Equal(1, history.StepCount);
        Assert.Equal(1, history.CurrentIndex);
        Assert.Equal(1, history.UndoCount);
        Assert.Equal(0, history.RedoCount);
        Assert.True(history.CanUndo);
        Assert.False(history.CanRedo);
        Assert.Equal(new[] { "place" }, history.StepNames);
    }

    [Fact]
    public void Undo_and_redo_move_the_cursor_together_with_the_counts()
    {
        EditCommandHistory history = new();
        history.Record(new FakeCommand("place"));
        history.Record(new FakeCommand("move"));

        ApplyReport undoReport = new();
        Assert.True(history.Undo(undoReport), undoReport.ToSummary("undo"));
        Assert.Equal(2, history.StepCount);
        Assert.Equal(1, history.CurrentIndex);
        Assert.Equal(1, history.UndoCount);
        Assert.Equal(1, history.RedoCount);
        Assert.True(history.CanUndo);
        Assert.True(history.CanRedo);

        ApplyReport redoReport = new();
        Assert.True(history.Redo(redoReport), redoReport.ToSummary("redo"));
        Assert.Equal(2, history.StepCount);
        Assert.Equal(2, history.CurrentIndex);
        Assert.Equal(2, history.UndoCount);
        Assert.Equal(0, history.RedoCount);
        Assert.False(history.CanRedo);
    }

    [Fact]
    public void Undoing_every_step_leaves_the_cursor_before_the_first_step()
    {
        EditCommandHistory history = new();
        history.Record(new FakeCommand("place"));
        history.Record(new FakeCommand("move"));
        ApplyReport report = new();
        Assert.True(history.Undo(report));
        Assert.True(history.Undo(report), report.ToSummary("undo twice"));

        Assert.Equal(2, history.StepCount);
        Assert.Equal(0, history.CurrentIndex);
        Assert.Equal(0, history.UndoCount);
        Assert.Equal(2, history.RedoCount);
        Assert.False(history.CanUndo);
        Assert.True(history.CanRedo);
        Assert.Equal(new[] { "place", "move" }, history.StepNames);
    }

    [Fact]
    public void Recording_from_a_rewound_position_discards_the_later_steps()
    {
        EditCommandHistory history = new();
        history.Record(new FakeCommand("place"));
        history.Record(new FakeCommand("move"));
        history.Record(new FakeCommand("delete"));
        ApplyReport report = new();
        Assert.True(history.Undo(report));
        Assert.True(history.Undo(report), report.ToSummary("undo twice"));

        history.Record(new FakeCommand("property"));

        Assert.Equal(2, history.StepCount);
        Assert.Equal(2, history.CurrentIndex);
        Assert.Equal(2, history.UndoCount);
        Assert.Equal(0, history.RedoCount);
        Assert.False(history.CanRedo);
        Assert.Equal(new[] { "place", "property" }, history.StepNames);
    }

    [Fact]
    public void Recording_after_undoing_everything_replaces_the_whole_history()
    {
        EditCommandHistory history = new();
        history.Record(new FakeCommand("place"));
        ApplyReport report = new();
        Assert.True(history.Undo(report));

        history.Record(new FakeCommand("move"));

        Assert.Equal(1, history.StepCount);
        Assert.Equal(1, history.CurrentIndex);
        Assert.Equal(0, history.RedoCount);
        Assert.Equal(new[] { "move" }, history.StepNames);
    }

    [Fact]
    public void Clear_resets_the_steps_and_the_cursor()
    {
        EditCommandHistory history = new();
        history.Record(new FakeCommand("place"));
        history.Record(new FakeCommand("move"));
        ApplyReport report = new();
        Assert.True(history.Undo(report));

        history.Clear();

        Assert.Equal(0, history.StepCount);
        Assert.Equal(0, history.CurrentIndex);
        Assert.Equal(0, history.UndoCount);
        Assert.Equal(0, history.RedoCount);
        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
        Assert.Empty(history.StepNames);
    }

    [Fact]
    public void Step_names_are_listed_oldest_first()
    {
        EditCommandHistory history = new();
        history.Record(new FakeCommand("place"));
        history.Record(new FakeCommand("transform"));
        history.Record(new FakeCommand("delete"));

        Assert.Equal(new[] { "place", "transform", "delete" }, history.StepNames);
    }

    [Fact]
    public void Long_histories_keep_every_step_and_the_first_step_stays_first()
    {
        EditCommandHistory history = new();
        const int count = 500;
        for (int index = 0; index < count; index++)
        {
            history.Record(new FakeCommand("step-" + index));
        }

        Assert.Equal(count, history.StepCount);
        Assert.Equal(count, history.CurrentIndex);
        Assert.Equal(count, history.UndoCount);
        Assert.Equal(count, history.StepNames.Count);
        Assert.Equal("step-0", history.StepNames[0]);
        Assert.Equal("step-499", history.StepNames[count - 1]);

        ApplyReport report = new();
        for (int index = 0; index < count; index++)
        {
            Assert.True(history.Undo(report), report.ToSummary("undo all"));
        }

        Assert.Equal(count, history.StepCount);
        Assert.Equal(0, history.CurrentIndex);
        Assert.Equal("step-0", history.StepNames[0]);
    }

    [Fact]
    public void Undo_without_steps_reports_the_existing_empty_code_and_keeps_the_cursor()
    {
        EditCommandHistory history = new();
        ApplyReport report = new();

        Assert.False(history.Undo(report));

        Assert.Contains(report.Entries, entry => entry.Code == ReportCodes.UndoEmpty);
        Assert.Equal(0, history.StepCount);
        Assert.Equal(0, history.CurrentIndex);
    }

    [Fact]
    public void Redo_without_later_steps_reports_the_existing_empty_code_and_keeps_the_cursor()
    {
        EditCommandHistory history = new();
        history.Record(new FakeCommand("place"));
        ApplyReport report = new();

        Assert.False(history.Redo(report));

        Assert.Contains(report.Entries, entry => entry.Code == ReportCodes.RedoEmpty);
        Assert.Equal(1, history.StepCount);
        Assert.Equal(1, history.CurrentIndex);
    }

    [Fact]
    public void Failed_undo_keeps_the_step_available_and_reports_the_failure()
    {
        EditCommandHistory history = new();
        history.Record(new FakeCommand("place"));
        history.Record(new FakeCommand("move", undoSucceeds: false));
        ApplyReport report = new();

        Assert.False(history.Undo(report));

        Assert.True(report.HasErrors);
        Assert.Equal(2, history.StepCount);
        Assert.Equal(2, history.CurrentIndex);
        Assert.Equal(2, history.UndoCount);
        Assert.Equal(0, history.RedoCount);
        Assert.Equal(new[] { "place", "move" }, history.StepNames);
    }

    [Fact]
    public void Failed_redo_keeps_the_step_available_and_reports_the_failure()
    {
        EditCommandHistory history = new();
        history.Record(new FakeCommand("place"));
        history.Record(new FakeCommand("move", redoSucceeds: false));
        ApplyReport undoReport = new();
        Assert.True(history.Undo(undoReport));
        ApplyReport report = new();

        Assert.False(history.Redo(report));

        Assert.True(report.HasErrors);
        Assert.Equal(2, history.StepCount);
        Assert.Equal(1, history.CurrentIndex);
        Assert.Equal(1, history.UndoCount);
        Assert.Equal(1, history.RedoCount);
    }

    [Fact]
    public void Try_jump_backwards_and_forwards_matches_repeated_undo_and_redo()
    {
        EditCommandHistory history = new();
        FakeCommand place = new("place");
        FakeCommand move = new("move");
        FakeCommand delete = new("delete");
        FakeCommand property = new("property");
        history.Record(place);
        history.Record(move);
        history.Record(delete);
        history.Record(property);

        ApplyReport backwards = new();
        Assert.True(history.TryJumpTo(1, backwards), backwards.ToSummary("jump back"));

        Assert.Equal(1, history.CurrentIndex);
        Assert.Equal(0, place.UndoCount);
        Assert.Equal(1, move.UndoCount);
        Assert.Equal(1, delete.UndoCount);
        Assert.Equal(1, property.UndoCount);
        Assert.Equal(4, history.StepCount);

        ApplyReport forwards = new();
        Assert.True(history.TryJumpTo(3, forwards), forwards.ToSummary("jump forward"));

        Assert.Equal(3, history.CurrentIndex);
        Assert.Equal(1, move.RedoCount);
        Assert.Equal(1, delete.RedoCount);
        Assert.Equal(0, property.RedoCount);
        Assert.Equal(4, history.StepCount);
        Assert.Equal(new[] { "place", "move", "delete", "property" }, history.StepNames);
    }

    [Fact]
    public void Try_jump_to_the_whole_history_boundaries_reaches_the_before_first_and_last_states()
    {
        EditCommandHistory history = new();
        history.Record(new FakeCommand("place"));
        history.Record(new FakeCommand("move"));

        ApplyReport first = new();
        Assert.True(history.TryJumpTo(0, first), first.ToSummary("jump to before first"));
        Assert.Equal(0, history.CurrentIndex);
        Assert.Equal(2, history.RedoCount);

        ApplyReport last = new();
        Assert.True(history.TryJumpTo(2, last), last.ToSummary("jump to last"));
        Assert.Equal(2, history.CurrentIndex);
        Assert.Equal(0, history.RedoCount);
    }

    [Fact]
    public void Try_jump_to_the_current_index_changes_nothing()
    {
        EditCommandHistory history = new();
        FakeCommand place = new("place");
        history.Record(place);
        ApplyReport report = new();

        Assert.True(history.TryJumpTo(1, report));

        Assert.Equal(1, history.CurrentIndex);
        Assert.Equal(0, place.UndoCount);
        Assert.Equal(0, place.RedoCount);
        Assert.Empty(report.Entries);
    }

    [Fact]
    public void Try_jump_that_fails_stops_at_the_last_successful_step_and_keeps_the_list()
    {
        EditCommandHistory history = new();
        history.Record(new FakeCommand("place"));
        history.Record(new FakeCommand("move"));
        history.Record(new FakeCommand("delete", undoSucceeds: false));
        history.Record(new FakeCommand("property"));
        ApplyReport report = new();

        Assert.False(history.TryJumpTo(0, report));

        Assert.True(report.HasErrors);
        Assert.Equal(4, history.StepCount);
        Assert.Equal(3, history.CurrentIndex);
        Assert.Equal(3, history.UndoCount);
        Assert.Equal(1, history.RedoCount);
        Assert.Equal(new[] { "place", "move", "delete", "property" }, history.StepNames);
    }

    [Fact]
    public void Try_jump_rejects_an_index_outside_the_recorded_steps()
    {
        EditCommandHistory history = new();
        history.Record(new FakeCommand("place"));

        Assert.Throws<ArgumentOutOfRangeException>(() => history.TryJumpTo(-1, new ApplyReport()));
        Assert.Throws<ArgumentOutOfRangeException>(() => history.TryJumpTo(2, new ApplyReport()));
        Assert.Throws<ArgumentNullException>(() => history.TryJumpTo(1, null));
        Assert.Equal(1, history.CurrentIndex);
        Assert.Equal(1, history.StepCount);
    }

    private sealed class FakeCommand : IReversibleEditCommand
    {
        private readonly bool _undoSucceeds;
        private readonly bool _redoSucceeds;

        internal FakeCommand(
            string name,
            bool undoSucceeds = true,
            bool redoSucceeds = true)
        {
            Name = name;
            _undoSucceeds = undoSucceeds;
            _redoSucceeds = redoSucceeds;
        }

        public string Name { get; }

        internal int UndoCount { get; private set; }
        internal int RedoCount { get; private set; }

        public bool Undo(ApplyReport report)
        {
            UndoCount++;
            if (!_undoSucceeds)
            {
                report.Error(
                    ReportCodes.HistoryRestoreFailed,
                    Name,
                    "The fake step cannot be undone.");
                return false;
            }

            return true;
        }

        public bool Redo(ApplyReport report)
        {
            RedoCount++;
            if (!_redoSucceeds)
            {
                report.Error(
                    ReportCodes.HistoryRestoreFailed,
                    Name,
                    "The fake step cannot be redone.");
                return false;
            }

            return true;
        }
    }
}