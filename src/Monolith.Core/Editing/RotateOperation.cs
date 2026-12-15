using System.Numerics;
using Monolith.Core.Scenes;

namespace Monolith.Core.Editing;

/// <summary>
/// R, or a ring of the rotate gizmo. The angle is how far the mouse has swept around the pivot on
/// screen (full turns count), about the line of sight, or about an axis when held to one.
/// R pressed again is the trackball: the mouse rolls the objects like a ball.
///
/// Signs are Blender's: about an axis a typed number turns right-handed, but free (about the line
/// of sight) positive is clockwise on screen.
/// </summary>
public sealed class RotateOperation : TransformOperation
{
    /// <summary>Ctrl steps; with Shift, 1°.</summary>
    public const float StepDegrees = 5f;

    private const float TrackballDegreesPerPixel = 0.01f * 180f / MathF.PI;

    private readonly Vector3 _viewForward, _viewRight, _viewUp, _towardsEye;
    private Vector2 _lastMouse;
    private float _swept;       // counter-clockwise on screen
    private Vector2 _rolled;    // trackball: pixels moved
    private float _step;

    /// <param name="viewForward">The direction the camera looks.</param>
    /// <param name="viewRight">The direction to the right on screen.</param>
    /// <param name="towardsEye">From the pivot to the camera: decides which way round an axis follows the mouse.</param>
    public RotateOperation(Scene scene, Vector2 mouse, Vector3 viewForward, Vector3 viewRight, Vector3 towardsEye, int? axis = null) : base(scene)
    {
        _viewForward = viewForward;
        _viewRight = viewRight;
        _viewUp = Vector3.Cross(viewRight, viewForward);
        _towardsEye = towardsEye;
        _lastMouse = mouse;
        if (axis is not { } a) return;
        Constraint = TransformConstraint.Axis;
        ConstraintAxis = a;
    }

    public override TransformKind Kind => TransformKind.Rotate;
    public override string TypedUnit => "degrees";
    public override int FieldCount => Trackball ? 2 : 1;

    public bool Trackball { get; private set; }

    /// <summary>The turn so far in degrees (not used by the trackball).</summary>
    public float Degrees
    {
        get
        {
            if (Typed.FirstOrDefault() is { } typed) return typed;
            float degrees = Stepped(_swept);
            if (Axis is not { } a) return -degrees;
            // An axis pointing away from us turns the other way on screen: keep following the mouse.
            return Vector3.Dot(MouseAxis(a), _towardsEye) < 0 ? -degrees : degrees;
        }
    }

    /// <summary>R during R: trackball on or off. Either way it starts over from where the mouse is.</summary>
    public void ToggleTrackball()
    {
        bool on = !Trackball;
        Free();
        Trackball = on;
        _swept = 0;
        _rolled = Vector2.Zero;
        Apply();
    }

    public override void Update(in PointerSample pointer)
    {
        // Add up small turns instead of comparing with the start, so going round twice is 720°.
        // Both angles use the pivot's current place on screen, so zooming midway turns nothing.
        var from = _lastMouse - pointer.PivotOnScreen;
        var to = pointer.Mouse - pointer.PivotOnScreen;
        if (from.Length() > 1f && to.Length() > 1f) // right on the pivot there is no angle
        {
            // Screen Y points down, so the cross product is negated to count counter-clockwise.
            float cross = from.X * to.Y - from.Y * to.X;
            _swept += MathF.Atan2(-cross, Vector2.Dot(from, to)) * 180f / MathF.PI;
        }
        _rolled += pointer.Mouse - _lastMouse;
        _lastMouse = pointer.Mouse;
        _step = pointer.Steps ? pointer.Fine ? StepDegrees / 5f : StepDegrees : 0f;
        Apply();
    }

    /// <summary>A turn has no plane to hold to: Shift+X does the same as X.</summary>
    public override void TogglePlane(int axis) => ToggleAxis(axis);

    protected override void ConstraintChanged()
    {
        if (Constraint != TransformConstraint.Free) Trackball = false;
    }

    public override string Describe(IReadOnlyList<string> typed, int field)
    {
        if (!Trackball) return $"Rotate{ConstraintText}   {Field(typed, field, 0, Degrees, "0.00")}°";
        var (right, up) = TrackballDegrees;
        return $"Trackball   {Field(typed, field, 0, right, "0.00")}°   {Field(typed, field, 1, up, "0.00")}°";
    }

    private float Stepped(float degrees) => _step > 0 ? MathF.Round(degrees / _step) * _step : degrees;

    /// <summary>Degrees about the screen's right and up directions.</summary>
    private (float Right, float Up) TrackballDegrees => HasTyped
        ? (Typed.ElementAtOrDefault(0) ?? 0f, Typed.ElementAtOrDefault(1) ?? 0f)
        : (Stepped(_rolled.Y * TrackballDegreesPerPixel), Stepped(_rolled.X * TrackballDegreesPerPixel));

    protected override void Apply()
    {
        Vector3 free = _viewForward;
        float degrees = Degrees;
        if (Trackball)
        {
            var (right, up) = TrackballDegrees;
            var both = _viewRight * right + _viewUp * up;
            degrees = both.Length();
            if (degrees > 0) free = both / degrees;
        }

        SetTransforms(item =>
        {
            if (degrees == 0) return item.Start;
            var about = Axis is { } a ? Vector3.TransformNormal(AxisVector(a), AxesOf(item)) : free;
            var turn = Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(about), degrees * MathF.PI / 180f);
            return item.Start with
            {
                Position = item.Pivot + Vector3.TransformNormal(item.Start.Position - item.Pivot, turn),
                RotationDegrees = Transform.EulerDegrees(item.Start.RotationMatrix * turn, near: item.Start.RotationDegrees),
            };
        });
    }
}
