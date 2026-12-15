using System.Numerics;
using Monolith.Core.Editing;

namespace Monolith.Rendering;

/// <summary>
/// Triangle soup for the move, rotate and scale gizmos, in unit size (the renderer scales it to stay a constant
/// size on screen). Proportions come from <see cref="TransformGizmo"/> so drawing matches hit-testing.
/// </summary>
internal static class GizmoGeometry
{
    private const int Segments = 16;

    /// <summary>A shaft from the origin to <see cref="TransformGizmo.ConeStart"/>, then a cone to length 1.</summary>
    public static LineVertex[] Arrow(Vector3 axis, Vector4 color)
    {
        // Two directions perpendicular to the axis, to build circles around it.
        var u = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY));
        var v = Vector3.Cross(axis, u);
        Vector3 Ring(float along, float radius, int i)
        {
            float a = i * MathF.Tau / Segments;
            return axis * along + (u * MathF.Cos(a) + v * MathF.Sin(a)) * radius;
        }

        // Slightly darker sides than caps, so the shape reads as 3D without lighting.
        var side = color with { X = color.X * 0.85f, Y = color.Y * 0.85f, Z = color.Z * 0.85f };
        var tris = new List<LineVertex>();
        float start = TransformGizmo.CenterHalfSize * 1.2f;
        for (int i = 0; i < Segments; i++)
        {
            // Shaft (cylinder side).
            var a0 = Ring(start, TransformGizmo.ShaftRadius, i);
            var a1 = Ring(start, TransformGizmo.ShaftRadius, i + 1);
            var b0 = Ring(TransformGizmo.ConeStart, TransformGizmo.ShaftRadius, i);
            var b1 = Ring(TransformGizmo.ConeStart, TransformGizmo.ShaftRadius, i + 1);
            tris.AddRange([new(a0, side), new(b0, side), new(b1, side), new(a0, side), new(b1, side), new(a1, side)]);

            // Cone side and its base disc.
            var c0 = Ring(TransformGizmo.ConeStart, TransformGizmo.ConeRadius, i);
            var c1 = Ring(TransformGizmo.ConeStart, TransformGizmo.ConeRadius, i + 1);
            tris.AddRange([new(c0, color), new(axis, color), new(c1, color)]);
            tris.AddRange([new(c0, side), new(c1, side), new(axis * TransformGizmo.ConeStart, side)]);
        }
        return [.. tris];
    }

    /// <summary>Scale handle: a shaft from the middle ring to a box at length 1.</summary>
    public static LineVertex[] ScaleHandle(Vector3 axis, Vector4 color)
    {
        var u = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY));
        var v = Vector3.Cross(axis, u);
        var side = color with { X = color.X * 0.85f, Y = color.Y * 0.85f, Z = color.Z * 0.85f };
        float end = 1f - TransformGizmo.ScaleBoxHalfSize;
        var tris = new List<LineVertex>();
        for (int i = 0; i < Segments; i++)
        {
            Vector3 P(float along, int k)
            {
                float a = k * MathF.Tau / Segments;
                return axis * along + (u * MathF.Cos(a) + v * MathF.Sin(a)) * TransformGizmo.ShaftRadius;
            }
            Vector3 a0 = P(TransformGizmo.ScaleRingRadius, i), a1 = P(TransformGizmo.ScaleRingRadius, i + 1), b0 = P(end, i), b1 = P(end, i + 1);
            tris.AddRange([new(a0, side), new(b0, side), new(b1, side), new(a0, side), new(b1, side), new(a1, side)]);
        }
        foreach (var vertex in Box(TransformGizmo.ScaleBoxHalfSize, color))
            tris.Add(vertex with { Position = vertex.Position + axis * end });
        return [.. tris];
    }

    /// <summary>The 3D cursor's red and white ring, radius 1, facing +Z.</summary>
    public static LineVertex[] CursorRing() => Ring(Vector3.UnitZ, 1f, 0.09f, turn => (int)(turn * 8) % 2 == 0
        ? new Vector4(0.95f, 0.22f, 0.22f, 1f)
        : new Vector4(1f, 1f, 1f, 1f));

    /// <summary>The 3D cursor's cross: a line each way along X, Y and Z, leaving the middle open.</summary>
    public static LineVertex[] CursorCross()
    {
        var color = new Vector4(0.85f, 0.85f, 0.9f, 1f);
        return [.. new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ }
            .SelectMany(axis => new[] { axis, -axis })
            .SelectMany(d => new LineVertex[] { new(d * 0.5f, color), new(d * 1.7f, color) })];
    }

    /// <summary>A thin ring around <paramref name="normal"/> for the gizmos.</summary>
    public static LineVertex[] Ring(Vector3 normal, float radius, Vector4 color) =>
        Ring(normal, radius, TransformGizmo.RingThickness, _ => color);

    /// <param name="colorAt">Colour for how far round the ring it is, 0 to 1.</param>
    private static LineVertex[] Ring(Vector3 normal, float radius, float thickness, Func<float, Vector4> colorAt)
    {
        const int around = 72, tube = 6;
        var u = Vector3.Normalize(Vector3.Cross(normal, MathF.Abs(normal.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY));
        var v = Vector3.Cross(normal, u);
        Vector3 P(int i, int j)
        {
            float a = i * MathF.Tau / around, b = j * MathF.Tau / tube;
            var outward = u * MathF.Cos(a) + v * MathF.Sin(a);
            return outward * (radius + MathF.Cos(b) * thickness) + normal * (MathF.Sin(b) * thickness);
        }
        var tris = new List<LineVertex>();
        for (int i = 0; i < around; i++)
        {
            var color = colorAt((i + 0.5f) / around);
            for (int j = 0; j < tube; j++)
                tris.AddRange([new(P(i, j), color), new(P(i + 1, j), color), new(P(i + 1, j + 1), color),
                               new(P(i, j), color), new(P(i + 1, j + 1), color), new(P(i, j + 1), color)]);
        }
        return [.. tris];
    }

    /// <summary>A ball just inside the rotate rings. Drawn into depth only, it hides their far halves.</summary>
    public static LineVertex[] RingOccluder()
    {
        const int around = 48, rows = 24;
        float radius = TransformGizmo.AxisRingRadius - TransformGizmo.RingThickness;
        LineVertex P(int i, int j)
        {
            float a = i * MathF.Tau / around, b = j * MathF.PI / rows;
            return new(new Vector3(MathF.Sin(b) * MathF.Cos(a), MathF.Sin(b) * MathF.Sin(a), MathF.Cos(b)) * radius, Vector4.One);
        }
        var tris = new List<LineVertex>();
        for (int i = 0; i < around; i++)
            for (int j = 0; j < rows; j++)
                tris.AddRange([P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j), P(i + 1, j + 1), P(i, j + 1)]);
        return [.. tris];
    }

    /// <summary>A small cube centred on the origin (the "move freely" handle).</summary>
    public static LineVertex[] Box(float half, Vector4 color)
    {
        var tris = new List<LineVertex>();
        // Each face: normal axis n, with in-plane axes s and t.
        foreach (var (n, s, t, shade) in new (Vector3, Vector3, Vector3, float)[]
                 {
                     (Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, 0.8f), (-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY, 0.8f),
                     (Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX, 1.0f), (-Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ, 0.6f),
                     (Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, 0.9f), (-Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX, 0.9f),
                 })
        {
            var c = color with { X = color.X * shade, Y = color.Y * shade, Z = color.Z * shade };
            Vector3 P(float a, float b) => (n + s * a + t * b) * half;
            tris.AddRange([new(P(-1, -1), c), new(P(1, -1), c), new(P(1, 1), c), new(P(-1, -1), c), new(P(1, 1), c), new(P(-1, 1), c)]);
        }
        return [.. tris];
    }
}
