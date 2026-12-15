using System.Numerics;
using Monolith.Core.Mathematics;

namespace Monolith.Core.Scenes;

/// <summary>What changed, so listeners can refresh only what they need.</summary>
[Flags]
public enum SceneChange
{
    None = 0,
    Objects = 1,     // added, removed, renamed, shown/hidden
    Selection = 2,
    Transforms = 4,
    Cursor = 8,      // the 3D cursor or the pivot point setting
    All = Objects | Selection | Transforms | Cursor,
}

/// <summary>What rotating and scaling happen about (the . key), in Blender's words.</summary>
public enum PivotPoint { BoundingBoxCenter, Cursor, IndividualOrigins, MedianPoint, ActiveElement }

/// <summary>
/// The objects in the document plus the current selection. Blender-style selection:
/// any number of objects can be selected, and one of them is the "active" object (the one
/// the properties panel shows).
///
/// This class only holds state and raises <see cref="Changed"/>. Undo and user-facing
/// operations live in <see cref="Editing.Editor"/>.
/// </summary>
public sealed class Scene
{
    private readonly List<SceneObject> _objects = [];
    private readonly HashSet<SceneObject> _selected = [];

    public event Action<SceneChange>? Changed;

    public IReadOnlyList<SceneObject> Objects => _objects;
    public IReadOnlyCollection<SceneObject> Selected => _selected;
    public SceneObject? Active { get; private set; }

    /// <summary>
    /// The 3D cursor: where new objects appear, and a pivot point. As in Blender, undo leaves it
    /// where it is.
    /// </summary>
    public Vector3 Cursor { get; private set; }

    public PivotPoint PivotPoint { get; private set; } = PivotPoint.MedianPoint;

    public void SetCursor(Vector3 position)
    {
        Cursor = position;
        Notify(SceneChange.Cursor);
    }

    public void SetPivotPoint(PivotPoint pivot)
    {
        PivotPoint = pivot;
        Notify(SceneChange.Cursor);
    }

    public bool IsSelected(SceneObject obj) => _selected.Contains(obj);

    /// <summary>Selected objects in scene order (stable, unlike the set).</summary>
    public IEnumerable<SceneObject> SelectedInOrder => _objects.Where(_selected.Contains);

    public void Add(SceneObject obj)
    {
        _objects.Add(obj);
        Notify(SceneChange.Objects);
    }

    public void Remove(SceneObject obj)
    {
        if (!_objects.Remove(obj)) return;
        bool wasSelected = _selected.Remove(obj);
        if (Active == obj) Active = null;
        Notify(SceneChange.Objects | (wasSelected ? SceneChange.Selection : 0));
    }

    /// <summary>Select one object. Without <paramref name="extend"/>, everything else is deselected.</summary>
    public void Select(SceneObject obj, bool extend = false)
    {
        if (!extend) _selected.Clear();
        _selected.Add(obj);
        Active = obj;
        Notify(SceneChange.Selection);
    }

    /// <summary>Shift+click behaviour: select (and make active), or deselect if it already was active.</summary>
    public void ToggleSelect(SceneObject obj)
    {
        if (_selected.Contains(obj) && Active == obj)
        {
            _selected.Remove(obj);
            Active = null;
        }
        else
        {
            _selected.Add(obj);
            Active = obj;
        }
        Notify(SceneChange.Selection);
    }

    public void SetSelection(IEnumerable<SceneObject> objects, SceneObject? active)
    {
        _selected.Clear();
        foreach (var o in objects)
            if (_objects.Contains(o)) _selected.Add(o);
        Active = active is not null && _selected.Contains(active) ? active : _selected.FirstOrDefault();
        Notify(SceneChange.Selection);
    }

    public void SelectAll() => SetSelection(_objects.Where(o => o.Visible), Active);

    /// <summary>Ctrl+I: select every visible object that isn't selected, and deselect the rest.</summary>
    public void InvertSelection()
    {
        var inverted = _objects.Where(o => o.Visible && !_selected.Contains(o)).ToList();
        SetSelection(inverted, inverted.LastOrDefault());
    }

    public void ClearSelection()
    {
        if (_selected.Count == 0 && Active is null) return;
        _selected.Clear();
        Active = null;
        Notify(SceneChange.Selection);
    }

    public void SetTransform(SceneObject obj, Transform transform)
    {
        obj.Transform = transform;
        Notify(SceneChange.Transforms);
    }

    /// <summary>Call after changing several objects' Transform directly (e.g. during a drag).</summary>
    public void NotifyTransformsChanged() => Notify(SceneChange.Transforms);

    /// <summary>Call after changing an object's Name or Visible directly.</summary>
    public void NotifyObjectsChanged() => Notify(SceneChange.Objects);

    /// <summary>
    /// The point the selection turns and scales about, and where the gizmo sits. Individual
    /// origins have no single point, so this gives the median for the mouse and gizmo.
    /// </summary>
    public Vector3? SelectionPivot()
    {
        if (_selected.Count == 0) return null;
        switch (PivotPoint)
        {
            case PivotPoint.Cursor:
                return Cursor;
            case PivotPoint.ActiveElement when Active is { } active && _selected.Contains(active):
                return active.Transform.Position;
            case PivotPoint.BoundingBoxCenter:
                var min = new Vector3(float.MaxValue);
                var max = new Vector3(float.MinValue);
                foreach (var o in _selected)
                {
                    min = Vector3.Min(min, o.Transform.Position);
                    max = Vector3.Max(max, o.Transform.Position);
                }
                return (min + max) / 2f;
            default:
                return SelectionMedian();
        }
    }

    /// <summary>The average of the selected objects' origins.</summary>
    public Vector3? SelectionMedian()
    {
        if (_selected.Count == 0) return null;
        var sum = Vector3.Zero;
        foreach (var o in _selected) sum += o.Transform.Position;
        return sum / _selected.Count;
    }

    /// <summary>Every visible object hit by the ray, nearest first.</summary>
    public IReadOnlyList<SceneObject> PickAll(Ray ray) =>
        [.. _objects.Where(o => o.Visible)
            .Select(o => (Object: o, Distance: Picking.RayMesh(ray, o.Mesh, o.Transform.Matrix)))
            .Where(h => h.Distance is not null)
            .OrderBy(h => h.Distance)
            .Select(h => h.Object)];

    /// <summary>Nearest visible object hit by the ray, if any.</summary>
    public (SceneObject Object, float Distance)? Pick(Ray ray)
    {
        (SceneObject, float)? best = null;
        foreach (var obj in _objects)
        {
            if (!obj.Visible) continue;
            if (Picking.RayMesh(ray, obj.Mesh, obj.Transform.Matrix) is { } d && (best is null || d < best.Value.Item2))
                best = (obj, d);
        }
        return best;
    }

    /// <summary>Blender-style unique name: "Cube", then "Cube.001", "Cube.002"...</summary>
    public string UniqueName(string baseName)
    {
        // Strip an existing ".123" suffix so duplicating "Cube.001" gives "Cube.002", not "Cube.001.001".
        int dot = baseName.LastIndexOf('.');
        if (dot > 0 && baseName.Length - dot == 4 && baseName[(dot + 1)..].All(char.IsDigit))
            baseName = baseName[..dot];

        var names = _objects.Select(o => o.Name).ToHashSet();
        if (!names.Contains(baseName)) return baseName;
        for (int i = 1; ; i++)
        {
            string candidate = $"{baseName}.{i:000}";
            if (!names.Contains(candidate)) return candidate;
        }
    }

    // ----- Undo support ------------------------------------------------------------------

    /// <summary>A copy of everything undo needs. Objects are kept by reference (meshes are shared).</summary>
    public sealed record State(
        IReadOnlyList<(SceneObject Object, Geometry.Mesh Mesh, Transform Transform, string Name, bool Visible)> Objects,
        IReadOnlyList<SceneObject> Selected,
        SceneObject? Active);

    public State Capture() => new(
        _objects.Select(o => (o, o.Mesh, o.Transform, o.Name, o.Visible)).ToList(),
        _selected.ToList(),
        Active);

    public void Restore(State state)
    {
        _objects.Clear();
        foreach (var (obj, mesh, transform, name, visible) in state.Objects)
        {
            obj.Mesh = mesh;
            obj.Transform = transform;
            obj.Name = name;
            obj.Visible = visible;
            _objects.Add(obj);
        }
        _selected.Clear();
        foreach (var o in state.Selected) _selected.Add(o);
        Active = state.Active;
        Notify(SceneChange.All);
    }

    private void Notify(SceneChange change) => Changed?.Invoke(change);
}
