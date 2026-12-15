using System.Numerics;
using Monolith.Core.Scenes;

namespace Monolith.Core.Editing;

/// <summary>Which part of the move gizmo is under the mouse.</summary>
public enum GizmoHandle { None, AxisX, AxisY, AxisZ, Center }

/// <summary>
/// Shape and hit-testing of the move gizmo: three arrows (X red, Y green, Z blue) from the
/// selection pivot plus a small centre box for free movement. The renderer draws exactly these
/// proportions, so what you see is what you can grab.
///
/// The gizmo keeps a constant size on screen: <see cref="WorldSize"/> converts
/// <see cref="ScreenLength"/> pixels into metres at the pivot's depth.
/// </summary>
public static class MoveGizmo
{
    /// <summary>Arrow length on screen, in device-independent pixels.</summary>
    public const float ScreenLength = 95f;

    // Proportions of a unit-length arrow.
    public const float ShaftRadius = 0.022f;
    public const float ConeStart = 0.78f;
    public const float ConeRadius = 0.075f;
    public const float CenterHalfSize = 0.07f;

    private const float GrabRadiusPixels = 9f;

    public static float WorldSize(OrbitCamera camera, Vector3 pivot, float viewportHeight) =>
        camera.WorldSizeForPixels(pivot, ScreenLength, viewportHeight);

    public static int? AxisIndex(GizmoHandle h) => h switch
    {
        GizmoHandle.AxisX => 0,
        GizmoHandle.AxisY => 1,
        GizmoHandle.AxisZ => 2,
        _ => null,
    };

    /// <summary>Find the handle under <paramref name="mouse"/> (viewport units, top-left origin).</summary>
    public static GizmoHandle HitTest(OrbitCamera camera, Vector3 pivot, Vector2 mouse, float width, float height)
    {
        float size = WorldSize(camera, pivot, height);
        if (camera.WorldToScreen(pivot, width, height) is not { } centre) return GizmoHandle.None;

        if (Vector2.Distance(mouse, centre) <= GrabRadiusPixels + 2f) return GizmoHandle.Center;

        var best = GizmoHandle.None;
        float bestDistance = GrabRadiusPixels;
        for (int axis = 0; axis < 3; axis++)
        {
            var tip = camera.WorldToScreen(pivot + MoveOperation.AxisVector(axis) * size, width, height);
            if (tip is null) continue;
            // Start a little out from the centre so the centre box wins near the middle.
            var from = Vector2.Lerp(centre, tip.Value, 0.15f);
            float d = DistanceToSegment(mouse, from, tip.Value);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = (GizmoHandle)(axis + 1);
            }
        }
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
