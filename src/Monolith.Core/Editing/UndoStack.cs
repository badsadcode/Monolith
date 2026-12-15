using Monolith.Core.Scenes;

namespace Monolith.Core.Editing;

/// <summary>
/// Snapshot-based undo: before an operation, the scene's state is saved; undo puts it back.
/// Snapshots are cheap because meshes are shared and only transforms/names/flags are copied.
/// When meshes become editable (Edit Mode), mesh edits will need their own entries.
/// </summary>
public sealed class UndoStack(Scene scene, int limit = 200)
{
    private readonly LinkedList<(string Label, Scene.State State)> _undo = new();
    private readonly Stack<(string Label, Scene.State State)> _redo = new();

    public event Action? Changed;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public string? UndoLabel => _undo.Last?.Value.Label;
    public string? RedoLabel => _redo.TryPeek(out var r) ? r.Label : null;

    /// <summary>Call just before changing the scene. Clears the redo history.</summary>
    public void Record(string label)
    {
        _undo.AddLast((label, scene.Capture()));
        if (_undo.Count > limit) _undo.RemoveFirst();
        _redo.Clear();
        Changed?.Invoke();
    }

    /// <summary>Save a state captured earlier (e.g. at the start of a drag), once the change is confirmed.</summary>
    public void Record(string label, Scene.State before)
    {
        _undo.AddLast((label, before));
        if (_undo.Count > limit) _undo.RemoveFirst();
        _redo.Clear();
        Changed?.Invoke();
    }

    public bool Undo()
    {
        if (_undo.Last is not { } node) return false;
        _undo.RemoveLast();
        _redo.Push((node.Value.Label, scene.Capture()));
        scene.Restore(node.Value.State);
        Changed?.Invoke();
        return true;
    }

    public bool Redo()
    {
        if (!_redo.TryPop(out var entry)) return false;
        _undo.AddLast((entry.Label, scene.Capture()));
        scene.Restore(entry.State);
        Changed?.Invoke();
        return true;
    }
}
