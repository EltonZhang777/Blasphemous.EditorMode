using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Blasphemous.EditorMode.Editing;

/// <summary>Reversible domain command used by the editing session.</summary>
internal interface IReversibleEditCommand
{
    string Name { get; }
    bool Undo(ApplyReport report);
    bool Redo(ApplyReport report);
}

/// <summary>
/// Ordered edit steps for one editor page together with the cursor that identifies
/// the current step, so the list and the undo/redo directions cannot disagree.
/// </summary>
internal sealed class EditCommandHistory
{
    private readonly List<IReversibleEditCommand> _steps = [];
    private int _currentIndex;

    /// <summary>Number of recorded steps, including the steps after the cursor.</summary>
    internal int StepCount { get { return _steps.Count; } }

    /// <summary>
    /// Count of steps applied to the present state. It may precede the first step,
    /// which represents the state before any recorded edit.
    /// </summary>
    internal int CurrentIndex { get { return _currentIndex; } }

    /// <summary>Recorded step names ordered oldest first.</summary>
    internal ReadOnlyCollection<string> StepNames
    {
        get
        {
            List<string> names = new(_steps.Count);
            foreach (IReversibleEditCommand step in _steps)
            {
                names.Add(step.Name ?? string.Empty);
            }

            return new ReadOnlyCollection<string>(names);
        }
    }

    internal int UndoCount { get { return _currentIndex; } }
    internal int RedoCount { get { return _steps.Count - _currentIndex; } }
    internal bool CanUndo { get { return _currentIndex > 0; } }
    internal bool CanRedo { get { return _currentIndex < _steps.Count; } }

    internal void Record(IReversibleEditCommand command)
    {
        if (_currentIndex < _steps.Count)
        {
            _steps.RemoveRange(_currentIndex, _steps.Count - _currentIndex);
        }

        _steps.Add(command);
        _currentIndex = _steps.Count;
    }

    internal bool Undo(ApplyReport report)
    {
        if (_currentIndex == 0)
        {
            report.ErrorKey(
                ReportCodes.UndoEmpty,
                "$",
                "There is no edit command to undo.",
                false,
                LocalizationKeys.ReportMessageUndoEmpty);
            return false;
        }

        if (!_steps[_currentIndex - 1].Undo(report))
        {
            return false;
        }

        _currentIndex--;
        return true;
    }

    internal bool Redo(ApplyReport report)
    {
        if (_currentIndex == _steps.Count)
        {
            report.ErrorKey(
                ReportCodes.RedoEmpty,
                "$",
                "There is no edit command to redo.",
                false,
                LocalizationKeys.ReportMessageRedoEmpty);
            return false;
        }

        if (!_steps[_currentIndex].Redo(report))
        {
            return false;
        }

        _currentIndex++;
        return true;
    }

    /// <summary>
    /// Moves the cursor to <paramref name="index"/> as one operation that reports through
    /// one <see cref="ApplyReport"/>. A failing step stops the jump at the last successful
    /// step, leaves the recorded steps intact, and reports the failure.
    /// </summary>
    internal bool TryJumpTo(int index, ApplyReport report)
    {
        if (report == null)
        {
            throw new ArgumentNullException(nameof(report));
        }

        if (index < 0 || index > _steps.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                index,
                "The edit history index must be between zero and the step count.");
        }

        while (_currentIndex > index)
        {
            if (!Undo(report))
            {
                return false;
            }
        }

        while (_currentIndex < index)
        {
            if (!Redo(report))
            {
                return false;
            }
        }

        return true;
    }

    internal void Clear()
    {
        _steps.Clear();
        _currentIndex = 0;
    }
}