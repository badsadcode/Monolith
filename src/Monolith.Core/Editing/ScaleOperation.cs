using System.Numerics;
using Monolith.Core.Scenes;

namespace Monolith.Core.Editing;

/// <summary>
/// S, or a handle of the scale gizmo. The factor is the mouse's distance from the pivot on screen
/// compared with where it started: twice as far away is twice as big. Crossing to the other side
/// of the pivot mirrors (a negative factor). Distances between the objects scale too.
///
/// Objects have no shear, so a turned object scaled along world X can't simply be stretched along
/// X. Like Blender, each of its own axes grows by as much as the stretch makes that axis longer.
/// </summary>
public sealed class ScaleOperation : TransformOperation
{
    /// <summary>Ctrl steps; a tenth of it with Shift.</summary>
    public const float Step = 0.1f;

    // Starting right on the pivot would make the first pixel a huge factor.
    private const float MinStartDistance = 4f;

    private readonly Vector2 _startMouse;
    private float _mouseFactor = 1f;

    public ScaleOperation(Scene scene, Vector2 mouse, int? axis = null) : base(scene)
    {
        _startMouse = mouse;
        if (axis is not { } a) return;
        Constraint = TransformConstraint.Axis;
        ConstraintAxis = a;
    }

    public override TransformKind Kind => TransformKind.Scale;
    public override string TypedUnit => "factor";

    /// <summary>The factor along each of the axes it's held to.</summary>
    public Vector3 Factors
    {
        get
        {
            var factors = Vector3.One;
            // One typed number scales every allowed axis; once Tab fills another, each has its own.
            bool separate = Typed.Skip(1).Any(v => v is not null);
            int index = 0;
            for (int i = 0; i < 3; i++)
            {
                if (!Allows(i)) continue;
                factors[i] = !HasTyped ? _mouseFactor : separate ? Typed.ElementAtOrDefault(index++) ?? 1f : Typed[0] ?? 1f;
            }
            return factors;
        }
    }

    public override void Update(in PointerSample pointer)
    {
        var from = _startMouse - pointer.PivotOnScreen;
        var to = pointer.Mouse - pointer.PivotOnScreen;
        _mouseFactor = to.Length() / MathF.Max(from.Length(), MinStartDistance);
        if (Vector2.Dot(from, to) < 0) _mouseFactor = -_mouseFactor;
        if (pointer.Steps)
        {
            float step = pointer.Fine ? Step / 10f : Step;
            _mouseFactor = MathF.Round(_mouseFactor / step) * step;
        }
        Apply();
    }

    public override string Describe(IReadOnlyList<string> typed, int field)
    {
        var factors = Factors;
        bool uniform = Constraint == TransformConstraint.Free && factors.X == factors.Y && factors.Y == factors.Z && field == 0;
        var parts = Enumerable.Range(0, 3).Where(Allows)
            .Select((axis, index) => $"{(Axis is null && !uniform ? AxisNames[axis] + " " : "")}{Field(typed, field, index, factors[axis], "0.0000")}");
        return $"Scale{ConstraintText}   {(uniform ? parts.First() : string.Join("   ", parts))}";
    }

    protected override void Apply()
    {
        var factors = Factors;
        SetTransforms(item =>
        {
            if (factors == Vector3.One) return item.Start;
            // Stretch along the held axes: into them, scale, and back.
            var axes = AxesOf(item);
            var stretch = Matrix4x4.Transpose(axes) * Matrix4x4.CreateScale(factors) * axes;

            var scale = item.Start.Scale;
            var rotation = item.Start.RotationMatrix;
            for (int i = 0; i < 3; i++)
            {
                var own = Vector3.TransformNormal(AxisVector(i), rotation);
                var stretched = Vector3.TransformNormal(own, stretch);
                float grown = MathF.Round(stretched.Length(), 6); // rounding drops float noise
                scale[i] *= Vector3.Dot(own, stretched) < 0 ? -grown : grown;
            }
            return item.Start with
            {
                Scale = scale,
                Position = item.Pivot + Vector3.TransformNormal(item.Start.Position - item.Pivot, stretch),
            };
        });
    }
}
