using System.Numerics;
using Monolith.Core.Mathematics;
using Monolith.Core.Scenes;

namespace Monolith.Core.Editing;

/// <summary>
/// G, a right-drag, or the move gizmo. How the mouse maps to movement:
///   free   → the selection slides in the plane through the pivot facing the camera;
///   axis   → along the axis, following the point on it nearest the mouse ray;
///   plane  → in the plane, following where the mouse ray meets it;
///   typed  → exact metres per axis (Tab goes to the next one).
/// For G the axis line / plane runs through the point under the cursor (so the object follows the
/// cursor exactly); for the gizmo through the pivot, where the arrows are drawn.
/// Movement is measured from where the mouse was when the move (or the constraint) began, so the
/// object never jumps.
/// </summary>
public sealed class MoveOperation : TransformOperation
{
    /// <summary>Ctrl steps in metres: Blender's grid increment. A tenth of it with Shift.</summary>
    public const float StepMetres = 1f;

    private readonly Vector3 _viewNormal;
    private readonly bool _followCursor;
    private Vector3 _lineOrigin;
    private Vector3 _anchor;
    private Vector3 _mouseDelta;
    private float _step;
    private Ray _lastRay;

    /// <param name="followCursor">
    /// True for G (axis lines and planes pass through the point under the cursor),
    /// false for the gizmo (they pass through the pivot, along the drawn arrows).
    /// </param>
    public MoveOperation(Scene scene, Ray startRay, Vector3 viewForward, int? axis = null, bool followCursor = false)
        : base(scene)
    {
        _viewNormal = viewForward;
        _followCursor = followCursor;
        _lastRay = startRay;
        _lineOrigin = followCursor ? CursorPoint(startRay) : Pivot;
        if (axis is { } a)
        {
            Constraint = TransformConstraint.Axis;
            ConstraintAxis = a;
        }
        _anchor = Project(startRay) ?? Pivot;
    }

    public override TransformKind Kind => TransformKind.Move;
    public override string TypedUnit => "metres";

    /// <summary>The current offset, along the axes it's held to (the world's, or the object's own).</summary>
    public Vector3 Delta
    {
        get
        {
            var delta = Vector3.Zero;
            int index = 0;
            for (int i = 0; i < 3; i++)
            {
                if (!Allows(i)) continue;
                if (HasTyped) { delta[i] = Typed.ElementAtOrDefault(index++) ?? 0f; continue; }
                float along = Vector3.Dot(_mouseDelta, MouseAxis(i));
                delta[i] = _step > 0 ? MathF.Round(along / _step) * _step : along;
            }
            return delta;
        }
    }

    public override void Update(in PointerSample pointer) =>
        Update(pointer.Ray, pointer.Steps ? pointer.Fine ? StepMetres / 10f : StepMetres : null);

    /// <summary>Follow the mouse. <paramref name="step"/> rounds the offset to multiples of that many metres.</summary>
    public void Update(Ray ray, float? step = null)
    {
        _lastRay = ray;
        _step = step ?? 0f;
        if (Project(ray) is { } point) _mouseDelta = Constrain(point - _anchor); // null: ray runs parallel, hold still
        Apply();
    }

    public override string Describe(IReadOnlyList<string> typed, int field)
    {
        var delta = Delta;
        var parts = Enumerable.Range(0, 3).Where(Allows)
            .Select((axis, index) => $"{(Axis is null ? AxisNames[axis] + " " : "")}{Field(typed, field, index, delta[axis], "0.000")} m");
        return $"Move{ConstraintText}   {string.Join("   ", parts)}";
    }

    protected override void ConstraintChanged()
    {
        // Keep only the part of the movement the new constraint allows, then re-anchor so
        // moving the mouse on continues smoothly from here. For G, the line or plane now runs
        // through where the cursor is (at the depth the free move used), so it keeps following.
        _mouseDelta = Constrain(_mouseDelta);
        if (_followCursor) _lineOrigin = CursorPoint(_lastRay);
        if (Project(_lastRay) is { } p) _anchor = p - _mouseDelta;
    }

    protected override void Apply()
    {
        var delta = Delta;
        SetTransforms(item => item.Start with { Position = item.Start.Position + Vector3.TransformNormal(delta, AxesOf(item)) });
    }

    private Vector3 Constrain(Vector3 delta)
    {
        var dir = MouseAxis(ConstraintAxis);
        return Constraint switch
        {
            TransformConstraint.Axis => dir * Vector3.Dot(delta, dir),
            TransformConstraint.Plane => delta - dir * Vector3.Dot(delta, dir),
            _ => delta,
        };
    }

    /// <summary>The point under the cursor at the free move's depth: the view plane through the pivot.</summary>
    private Vector3 CursorPoint(Ray ray) => ray.IntersectPlaneBothWays(Pivot, _viewNormal) ?? Pivot;

    private Vector3? Project(Ray ray)
    {
        var dir = MouseAxis(ConstraintAxis);
        switch (Constraint)
        {
            case TransformConstraint.Axis:
                return ray.ClosestParameterOnLine(_lineOrigin, dir) is { } s ? _lineOrigin + dir * s : null;
            case TransformConstraint.Plane:
                // Seen edge-on, the plane gives wild jumps; hold still instead.
                if (MathF.Abs(Vector3.Dot(ray.Direction, dir)) < 0.02f) return null;
                return ray.IntersectPlaneBothWays(_lineOrigin, dir);
            default:
                return ray.IntersectPlaneBothWays(Pivot, _viewNormal);
        }
    }
}
