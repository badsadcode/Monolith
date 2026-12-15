using System.Numerics;
using Monolith.Core.Mathematics;
using Monolith.Core.Scenes;

namespace Monolith.Core.Editing;

/// <summary>How a move is held: free in the view plane, along one axis, or in a plane leaving one axis out.</summary>
public enum MoveConstraint { Free, Axis, Plane }

/// <summary>
/// One interactive move in progress: started by the G key or by grabbing the move gizmo,
/// fed the mouse ray every frame, then committed or cancelled.
///
/// How the mouse maps to movement (as in Blender / NoorMesh):
///   free   → the selection slides in the plane through the pivot facing the camera;
///   axis   → along a world axis (X / Y / Z), following the point on the axis line nearest the mouse ray;
///   plane  → in the plane that leaves one axis out (Shift+X / Y / Z), following where the mouse ray meets it;
///   typed  → a number typed on the keyboard overrides the mouse: that many metres along the axis.
/// For G the axis line / plane runs through the point under the cursor (so the object follows the
/// cursor exactly); for the gizmo through the pivot, where the arrows are drawn.
/// Movement is measured from where the mouse was when the move (or the constraint) began, so the
/// object never jumps.
/// </summary>
public sealed class MoveOperation
{
    private readonly Scene _scene;
    private readonly List<(SceneObject Object, Transform Start)> _objects;
    private readonly Vector3 _pivot;
    private readonly Vector3 _viewNormal;
    private readonly bool _followCursor;
    private Vector3 _lineOrigin;
    private Vector3 _anchor;
    private Vector3 _mouseDelta;
    private Ray _lastRay;

    /// <summary>State before the move started, for undo or cancel.</summary>
    public Scene.State Before { get; }

    public MoveConstraint Constraint { get; private set; }

    /// <summary>The axis (0 = X, 1 = Y, 2 = Z) held to, or left out of the plane. Meaningless when free.</summary>
    public int ConstraintAxis { get; private set; }

    /// <summary>Axis index when held to a single axis, else null.</summary>
    public int? Axis => Constraint == MoveConstraint.Axis ? ConstraintAxis : null;

    /// <summary>A typed distance in metres overriding the mouse, or null.</summary>
    public float? Typed { get; private set; }

    /// <summary>The current offset from the starting positions.</summary>
    public Vector3 Delta { get; private set; }

    /// <summary>Where the selection centre started (for drawing the constraint line).</summary>
    public Vector3 Pivot => _pivot;

    /// <param name="followCursor">
    /// True for G (axis lines and planes pass through the point under the cursor),
    /// false for the gizmo (they pass through the pivot, along the drawn arrows).
    /// </param>
    public MoveOperation(Scene scene, Ray startRay, Vector3 viewForward, int? axis = null, bool followCursor = false)
    {
        _scene = scene;
        Before = scene.Capture();
        _objects = scene.SelectedInOrder.Select(o => (o, o.Transform)).ToList();
        _pivot = scene.SelectionPivot() ?? Vector3.Zero;
        _viewNormal = viewForward;
        _followCursor = followCursor;
        _lastRay = startRay;
        _lineOrigin = followCursor ? CursorPoint(startRay) : _pivot;
        if (axis is { } a)
        {
            Constraint = MoveConstraint.Axis;
            ConstraintAxis = a;
        }
        _anchor = Project(startRay) ?? _pivot;
    }

    public bool IsEmpty => _objects.Count == 0;

    public static Vector3 AxisVector(int axis) => axis switch
    {
        0 => Vector3.UnitX,
        1 => Vector3.UnitY,
        _ => Vector3.UnitZ,
    };

    /// <summary>X/Y/Z pressed during G: hold to that axis, or free it if it already was (Blender).</summary>
    public void ToggleAxis(int axis) =>
        Reconstrain(Constraint == MoveConstraint.Axis && ConstraintAxis == axis ? MoveConstraint.Free : MoveConstraint.Axis, axis);

    /// <summary>Shift+X/Y/Z during G: move in the plane leaving that axis out, or free it if it already was.</summary>
    public void TogglePlane(int axis) =>
        Reconstrain(Constraint == MoveConstraint.Plane && ConstraintAxis == axis ? MoveConstraint.Free : MoveConstraint.Plane, axis);

    /// <summary>Hold to an axis without toggling (the middle-button axis pick).</summary>
    public void SetAxis(int axis)
    {
        if (Constraint == MoveConstraint.Axis && ConstraintAxis == axis) return;
        Reconstrain(MoveConstraint.Axis, axis);
    }

    /// <summary>Drop any constraint (a middle click during G).</summary>
    public void Free()
    {
        if (Constraint != MoveConstraint.Free) Reconstrain(MoveConstraint.Free, ConstraintAxis);
    }

    /// <summary>
    /// A number typed during the move (null clears it). The value is the distance along the held
    /// axis. With no axis held, typing holds to X (or, in a plane, to its first axis), as Blender does.
    /// </summary>
    public void SetTyped(float? metres)
    {
        Typed = metres;
        if (metres is not null && Constraint != MoveConstraint.Axis)
            Reconstrain(MoveConstraint.Axis, Constraint == MoveConstraint.Plane ? (ConstraintAxis + 1) % 3 : 0);
        Apply();
    }

    /// <summary>Follow the mouse. <paramref name="snap"/> rounds the offset to multiples of that many metres.</summary>
    public void Update(Ray ray, float? snap = null)
    {
        _lastRay = ray;
        if (Project(ray) is { } point) // null when the ray runs parallel: hold still
        {
            var delta = Constrain(point - _anchor);
            if (snap is > 0 and var s)
                delta = new Vector3(MathF.Round(delta.X / s) * s, MathF.Round(delta.Y / s) * s, MathF.Round(delta.Z / s) * s);
            _mouseDelta = delta;
        }
        Apply();
    }

    /// <summary>Keep the result; returns false if nothing actually moved.</summary>
    public bool Commit(UndoStack undo)
    {
        if (Delta == Vector3.Zero) return false;
        undo.Record(_objects.Count == 1 ? $"Move {_objects[0].Object.Name}" : $"Move {_objects.Count} objects", Before);
        return true;
    }

    /// <summary>Put everything back where it was.</summary>
    public void Cancel()
    {
        _mouseDelta = Vector3.Zero;
        Typed = null;
        Delta = Vector3.Zero;
        foreach (var (obj, start) in _objects) obj.Transform = start;
        _scene.NotifyTransformsChanged();
    }

    private void Reconstrain(MoveConstraint constraint, int axis)
    {
        Constraint = constraint;
        ConstraintAxis = axis;

        // Keep only the part of the movement the new constraint allows, then re-anchor so
        // moving the mouse on continues smoothly from here. For G, the line or plane now runs
        // through where the cursor is (at the depth the free move used), so it keeps following.
        _mouseDelta = Constrain(_mouseDelta);
        if (_followCursor) _lineOrigin = CursorPoint(_lastRay);
        if (Project(_lastRay) is { } p) _anchor = p - _mouseDelta;
        Apply();
    }

    private Vector3 Constrain(Vector3 delta)
    {
        var dir = AxisVector(ConstraintAxis);
        return Constraint switch
        {
            MoveConstraint.Axis => dir * Vector3.Dot(delta, dir),
            MoveConstraint.Plane => delta - dir * Vector3.Dot(delta, dir),
            _ => delta,
        };
    }

    private void Apply()
    {
        Delta = Typed is { } t && Constraint == MoveConstraint.Axis ? AxisVector(ConstraintAxis) * t : _mouseDelta;
        foreach (var (obj, start) in _objects)
            obj.Transform = start with { Position = start.Position + Delta };
        _scene.NotifyTransformsChanged();
    }

    /// <summary>The point under the cursor at the free move's depth: the view plane through the pivot.</summary>
    private Vector3 CursorPoint(Ray ray) => IntersectBothWays(ray, _pivot, _viewNormal) ?? _pivot;

    private Vector3? Project(Ray ray)
    {
        var dir = AxisVector(ConstraintAxis);
        switch (Constraint)
        {
            case MoveConstraint.Axis:
                return ray.ClosestParameterOnLine(_lineOrigin, dir) is { } s ? _lineOrigin + dir * s : null;
            case MoveConstraint.Plane:
                // Seen edge-on, the plane gives wild jumps; hold still instead.
                if (MathF.Abs(Vector3.Dot(ray.Direction, dir)) < 0.02f) return null;
                return IntersectBothWays(ray, _lineOrigin, dir);
            default:
                return IntersectBothWays(ray, _pivot, _viewNormal);
        }
    }

    /// <summary>Plane hit even when it's behind the ray origin (orthographic rays start far back).</summary>
    private static Vector3? IntersectBothWays(Ray ray, Vector3 point, Vector3 normal)
    {
        float denom = Vector3.Dot(ray.Direction, normal);
        if (MathF.Abs(denom) < 1e-6f) return null;
        return ray.At(Vector3.Dot(point - ray.Origin, normal) / denom);
    }
}
