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

    /// <summary>A fresh document: one 2 m cube around the world origin, selected, as Blender starts.</summary>
    public static Editor WithDefaultScene()
    {
        var editor = new Editor();
        var cube = new SceneObject("Cube", Primitives.Cube(2f), Transform.Identity);
        editor.Scene.Add(cube);
        editor.Scene.Select(cube);
        return editor;
    }

    /// <summary>Add a primitive at the 3D cursor (or <paramref name="position"/>) and make it the only selection.</summary>
    public SceneObject AddPrimitive(PrimitiveKind kind, Vector3? position = null)
    {
        Undo.Record($"Add {kind}");
        var mesh = kind switch
        {
            PrimitiveKind.Plane => Primitives.Plane(2f),
            _ => Primitives.Cube(2f),
        };
        var obj = new SceneObject(Scene.UniqueName(kind.ToString()), mesh, Transform.At(position ?? Scene.Cursor));
        Scene.Add(obj);
        Scene.Select(obj);
        return obj;
    }

    /// <summary>
    /// Change the selection as an undo step of its own, as Blender does. Nothing is recorded when
    /// the selection ends up the same.
    /// </summary>
    public void ChangeSelection(Action<Scene> change)
    {
        var before = Scene.Capture();
        change(Scene);
        if (!before.Selected.ToHashSet().SetEquals(Scene.Selected) || before.Active != Scene.Active)
            Undo.Record("Select", before);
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
    public bool ClearLocation() => ChangeSelected("Clear location", t => t with { Position = Vector3.Zero });

    /// <summary>Alt+R: selected objects turned back straight.</summary>
    public bool ClearRotation() => ChangeSelected("Clear rotation", t => t with { RotationDegrees = Vector3.Zero });

    /// <summary>Alt+S: selected objects back to their original size.</summary>
    public bool ClearScale() => ChangeSelected("Clear scale", t => t with { Scale = Vector3.One });

    // ----- Snap menu (Shift+S) -----------------------------------------------------------

    public void CursorToWorldOrigin() => Scene.SetCursor(Vector3.Zero);
    public void CursorToGrid() => Scene.SetCursor(OnGrid(Scene.Cursor));
    public void CursorToSelected() { if (Scene.SelectionMedian() is { } m) Scene.SetCursor(m); }
    public void CursorToActive() { if (Scene.Active is { } a) Scene.SetCursor(a.Transform.Position); }
    public bool SelectionToGrid() => ChangeSelected("Selection to grid", t => t with { Position = OnGrid(t.Position) });

    /// <summary>Put every selected object on the cursor, or with <paramref name="keepOffset"/> move them there as a group.</summary>
    public bool SelectionToCursor(bool keepOffset)
    {
        var target = Scene.Cursor;
        var offset = target - (Scene.SelectionMedian() ?? target);
        return ChangeSelected("Selection to cursor", t => t with { Position = keepOffset ? t.Position + offset : target });
    }

    public bool SelectionToActive() =>
        Scene.Active is { } a && ChangeSelected("Selection to active", t => t with { Position = a.Transform.Position });

    private static Vector3 OnGrid(Vector3 p) => new(MathF.Round(p.X), MathF.Round(p.Y), MathF.Round(p.Z));

    // ----- Set Origin and Apply: the mesh changes so the object looks the same ------------

    /// <summary>Move the objects' origins to the middle of their geometry.</summary>
    public bool OriginToGeometry() => SetOrigin("Origin to geometry", o => Vector3.Transform(o.Mesh.Median(), o.Transform.Matrix));

    /// <summary>Move the objects' origins to the 3D cursor (at the base, say, so an asset stands on it).</summary>
    public bool OriginToCursor() => SetOrigin("Origin to 3D cursor", _ => Scene.Cursor);

    /// <summary>Move the geometry so its middle is on the origin, which stays put.</summary>
    public bool GeometryToOrigin()
    {
        if (Scene.Selected.Count == 0) return false;
        Undo.Record("Geometry to origin");
        foreach (var o in Scene.SelectedInOrder) o.Mesh = o.Mesh.Transformed(Matrix4x4.CreateTranslation(-o.Mesh.Median()));
        Scene.NotifyTransformsChanged();
        return true;
    }

    private bool SetOrigin(string label, Func<SceneObject, Vector3> origin) =>
        Rebase(label, o => o.Transform with { Position = origin(o) });

    /// <summary>Ctrl+A: bake the chosen parts of the transform into the mesh and reset them.</summary>
    public bool ApplyTransform(bool location, bool rotation, bool scale)
    {
        string label = (location, rotation, scale) switch
        {
            (true, true, true) => "Apply all transforms",
            (true, false, false) => "Apply location",
            (false, true, false) => "Apply rotation",
            (false, false, true) => "Apply scale",
            _ => "Apply transforms",
        };
        return Rebase(label, o => new Transform(
            location ? Vector3.Zero : o.Transform.Position,
            rotation ? Vector3.Zero : o.Transform.RotationDegrees,
            scale ? Vector3.One : o.Transform.Scale));
    }

    /// <summary>Give objects a new transform while their geometry stays exactly where it is in the world.</summary>
    private bool Rebase(string label, Func<SceneObject, Transform> target)
    {
        var changes = new List<(SceneObject Object, Transform To, Matrix4x4 Bake)>();
        foreach (var o in Scene.SelectedInOrder)
        {
            var to = target(o);
            // An object flattened to 0 can't keep that 0 while its mesh is reworked: leave it alone.
            if (to == o.Transform || !Matrix4x4.Invert(to.Matrix, out var back)) continue;
            changes.Add((o, to, o.Transform.Matrix * back));
        }
        if (changes.Count == 0) return false;
        Undo.Record(label);
        foreach (var (o, to, bake) in changes)
        {
            o.Mesh = o.Mesh.Transformed(bake);
            o.Transform = to;
        }
        Scene.NotifyTransformsChanged();
        return true;
    }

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
