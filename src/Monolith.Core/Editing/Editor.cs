using System.Numerics;
using Monolith.Core.Geometry;
using Monolith.Core.Scenes;

namespace Monolith.Core.Editing;

public enum PrimitiveKind { Cube, Plane }

/// <summary>
/// The document being edited and every user-facing action on it. Menus, keyboard shortcuts
/// and the viewport all call in here, so each action has exactly one implementation and
/// one undo entry. No UI code: this is testable on its own.
/// </summary>
public sealed class Editor
{
    public Editor()
    {
        Undo = new UndoStack(Scene);
    }

    public Scene Scene { get; } = new();
    public UndoStack Undo { get; }

    /// <summary>A fresh document: one 2 m cube at the origin, selected.</summary>
    public static Editor WithDefaultScene()
    {
        var editor = new Editor();
        var cube = new SceneObject("Cube", Primitives.Cube(2f), Transform.Identity);
        editor.Scene.Add(cube);
        editor.Scene.Select(cube);
        return editor;
    }

    /// <summary>Add a primitive at <paramref name="position"/> and make it the only selection.</summary>
    public SceneObject AddPrimitive(PrimitiveKind kind, Vector3 position = default)
    {
        Undo.Record($"Add {kind}");
        var mesh = kind switch
        {
            PrimitiveKind.Plane => Primitives.Plane(2f),
            _ => Primitives.Cube(2f),
        };
        var obj = new SceneObject(Scene.UniqueName(kind.ToString()), mesh, Transform.At(position));
        Scene.Add(obj);
        Scene.Select(obj);
        return obj;
    }

    public bool DeleteSelected()
    {
        var doomed = Scene.SelectedInOrder.ToList();
        if (doomed.Count == 0) return false;
        Undo.Record(doomed.Count == 1 ? $"Delete {doomed[0].Name}" : $"Delete {doomed.Count} objects");
        foreach (var obj in doomed) Scene.Remove(obj);
        return true;
    }

    /// <summary>Copy the selected objects (sharing their meshes) and select the copies.</summary>
    public IReadOnlyList<SceneObject> DuplicateSelected()
    {
        var originals = Scene.SelectedInOrder.ToList();
        if (originals.Count == 0) return [];
        Undo.Record("Duplicate");
        var copies = new List<SceneObject>();
        SceneObject? activeCopy = null;
        foreach (var o in originals)
        {
            var copy = new SceneObject(Scene.UniqueName(o.Name), o.Mesh, o.Transform);
            Scene.Add(copy);
            copies.Add(copy);
            if (o == Scene.Active) activeCopy = copy;
        }
        Scene.SetSelection(copies, activeCopy ?? copies[^1]);
        return copies;
    }

    public void SetTransform(SceneObject obj, Transform transform)
    {
        if (obj.Transform == transform) return;
        Undo.Record($"Change {obj.Name}");
        Scene.SetTransform(obj, transform);
    }

    public void SetVisible(SceneObject obj, bool visible)
    {
        if (obj.Visible == visible) return;
        Undo.Record(visible ? $"Show {obj.Name}" : $"Hide {obj.Name}");
        obj.Visible = visible;
        Scene.NotifyObjectsChanged();
        // Hidden objects can't stay selected (you couldn't see what you're about to move).
        if (!visible && Scene.IsSelected(obj))
            Scene.SetSelection(Scene.Selected.Where(o => o != obj).ToList(), Scene.Active == obj ? null : Scene.Active);
    }

    /// <summary>H: hide the selected objects.</summary>
    public bool HideSelected() => Hide(Scene.SelectedInOrder.ToList(), "Hide");

    /// <summary>Shift+H: hide everything that isn't selected.</summary>
    public bool HideUnselected() => Hide(Scene.Objects.Where(o => o.Visible && !Scene.IsSelected(o)).ToList(), "Hide others");

    /// <summary>Alt+H: show everything hidden, selecting what reappears (as Blender does).</summary>
    public bool RevealAll()
    {
        var hidden = Scene.Objects.Where(o => !o.Visible).ToList();
        if (hidden.Count == 0) return false;
        Undo.Record("Show hidden");
        foreach (var o in hidden) o.Visible = true;
        Scene.NotifyObjectsChanged();
        Scene.SetSelection(Scene.Selected.Concat(hidden).ToList(), Scene.Active ?? hidden[^1]);
        return true;
    }

    private bool Hide(IReadOnlyList<SceneObject> objects, string label)
    {
        if (objects.Count == 0) return false;
        Undo.Record(label);
        foreach (var o in objects) o.Visible = false;
        Scene.NotifyObjectsChanged();
        var stillSelected = Scene.Selected.Where(o => o.Visible).ToList();
        Scene.SetSelection(stillSelected, stillSelected.Contains(Scene.Active!) ? Scene.Active : null);
        return true;
    }

    /// <summary>Alt+G: selected objects back to the origin.</summary>
    public bool ClearLocation() => ChangeSelected("Clear location", t => t with { Position = System.Numerics.Vector3.Zero });

    private bool ChangeSelected(string label, Func<Transform, Transform> change)
    {
        var objects = Scene.SelectedInOrder.Where(o => change(o.Transform) != o.Transform).ToList();
        if (objects.Count == 0) return false;
        Undo.Record(label);
        foreach (var o in objects) o.Transform = change(o.Transform);
        Scene.NotifyTransformsChanged();
        return true;
    }

    public bool Rename(SceneObject obj, string name)
    {
        name = name.Trim();
        if (name.Length == 0 || name == obj.Name) return false;
        Undo.Record($"Rename {obj.Name}");
        obj.Name = Scene.Objects.Any(o => o != obj && o.Name == name) ? Scene.UniqueName(name) : name;
        Scene.NotifyObjectsChanged();
        return true;
    }
}
