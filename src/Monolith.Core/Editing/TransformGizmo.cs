using System.Numerics;
using Monolith.Core.Scenes;

namespace Monolith.Core.Editing;

/// <summary>
/// Which part of a gizmo is under the mouse. AxisX/Y/Z is that axis's arrow, ring or handle.
/// Center is the one that isn't tied to an axis: the move gizmo's middle box, the rotate gizmo's
/// white ring (turn about the line of sight), the scale gizmo's small middle ring (scale evenly).
/// </summary>
public enum GizmoHandle { None, AxisX, AxisY, AxisZ, Center }

/// <summary>
/// Shape and hit-testing of the move, rotate and scale gizmos at the selection's pivot
/// (X red, Y green, Z blue). The renderer draws exactly these proportions, so what you see is
/// what you can grab. Gizmos keep a constant size on screen: <see cref="WorldSize"/> converts
/// <see cref="ScreenLength"/> pixels into metres at the pivot's depth.
/// </summary>
public static class TransformGizmo
{
    /// <summary>Length of an axis on screen, in device-independent pixels.</summary>
    public const float ScreenLength = 95f;

    // Proportions, as a share of that length.
    public const float ShaftRadius = 0.022f;
    public const float ConeStart = 0.78f;
    public const float ConeRadius = 0.075f;
    public const float CenterHalfSize = 0.07f;   // move: the middle box
    public const float AxisRingRadius = 0.85f;   // rotate: the coloured rings
    public const float ViewRingRadius = 1.05f;   // rotate: the white outer ring
    public const float RingThickness = 0.014f;
    public const float ScaleRingRadius = 0.25f;  // scale: the even-scale ring in the middle
    public const float ScaleBoxHalfSize = 0.06f; // scale: the box at the end of each axis

    private const float GrabRadiusPixels = 9f;
    private const int RingSamples = 64;

    public static float WorldSize(OrbitCamera camera, Vector3 pivot, float viewportHeight) =>
        camera.WorldSizeForPixels(pivot, ScreenLength, viewportHeight);

    public static int? AxisIndex(GizmoHandle h) => h switch
    {
        GizmoHandle.AxisX => 0,
        GizmoHandle.AxisY => 1,
        GizmoHandle.AxisZ => 2,
        _ => null,
    };

    /// <summary>
    /// A ring seen edge-on is just a line through the middle: there is nothing to sweep around,
    /// so it's neither drawn nor grabbable (Blender fades them out too).
    /// </summary>
    public static bool RingVisible(OrbitCamera camera, Vector3 pivot, int axis) =>
        MathF.Abs(camera.TowardsEye(pivot)[axis]) > 0.1f;

    /// <summary>Find the handle under <paramref name="mouse"/> (viewport units, top-left origin).</summary>
    public static GizmoHandle HitTest(TransformKind kind, OrbitCamera camera, Vector3 pivot, Vector2 mouse, float width, float height)
    {
        float size = WorldSize(camera, pivot, height);
        if (camera.WorldToScreen(pivot, width, height) is not { } centre) return GizmoHandle.None;
        return kind switch
        {
            TransformKind.Rotate => HitRings(camera, pivot, size, mouse, width, height),
            TransformKind.Scale => MathF.Abs(Vector2.Distance(mouse, centre) - ScaleRingRadius * ScreenLength) <= GrabRadiusPixels * 0.7f
                ? GizmoHandle.Center
                : HitAxes(camera, pivot, centre, size, mouse, width, height, from: ScaleRingRadius),
            // Start a little out from the middle so the centre box wins near it.
            _ => Vector2.Distance(mouse, centre) <= GrabRadiusPixels + 2f
                ? GizmoHandle.Center
                : HitAxes(camera, pivot, centre, size, mouse, width, height, from: 0.15f),
        };
    }

    private static GizmoHandle HitAxes(OrbitCamera camera, Vector3 pivot, Vector2 centre, float size, Vector2 mouse,
        float width, float height, float from)
    {
        var best = GizmoHandle.None;
        float bestDistance = GrabRadiusPixels;
        for (int axis = 0; axis < 3; axis++)
        {
            if (camera.WorldToScreen(pivot + TransformOperation.AxisVector(axis) * size, width, height) is not { } tip) continue;
            if (Vector2.Distance(centre, tip) < GrabRadiusPixels) continue; // pointing at us: hidden behind the middle
            float d = DistanceToSegment(mouse, Vector2.Lerp(centre, tip, from), tip);
            if (d >= bestDistance) continue;
            bestDistance = d;
            best = (GizmoHandle)(axis + 1);
        }
        return best;
    }

    private static GizmoHandle HitRings(OrbitCamera camera, Vector3 pivot, float size, Vector2 mouse, float width, float height)
    {
        var towardsEye = camera.TowardsEye(pivot);
        var best = GizmoHandle.None;
        float bestDistance = GrabRadiusPixels;

        void Test(GizmoHandle handle, Vector3 u, Vector3 v, float radius, bool frontOnly)
        {
            Vector2? last = null;
            for (int i = 0; i <= RingSamples; i++)
            {
                float a = i * MathF.Tau / RingSamples;
                var offset = u * MathF.Cos(a) + v * MathF.Sin(a);
                // The far half of a ring is hidden behind the near half, as it's drawn.
                bool hidden = frontOnly && Vector3.Dot(offset, towardsEye) < -0.02f;
                var p = hidden ? null : camera.WorldToScreen(pivot + offset * radius * size, width, height);
                if (last is { } q && p is { } r)
                {
                    float d = DistanceToSegment(mouse, q, r);
                    if (d < bestDistance) { bestDistance = d; best = handle; }
                }
                last = p;
            }
        }

        for (int axis = 0; axis < 3; axis++)
        {
            if (!RingVisible(camera, pivot, axis)) continue;
            Test((GizmoHandle)(axis + 1), TransformOperation.AxisVector((axis + 1) % 3), TransformOperation.AxisVector((axis + 2) % 3),
                AxisRingRadius, frontOnly: true);
        }
        var (right, up) = camera.ScreenAxes;
        Test(GizmoHandle.Center, right, up, ViewRingRadius, frontOnly: false);
        return best;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float len2 = ab.LengthSquared();
        float t = len2 < 1e-6f ? 0 : Math.Clamp(Vector2.Dot(p - a, ab) / len2, 0, 1);
        return Vector2.Distance(p, a + ab * t);
    }
}
