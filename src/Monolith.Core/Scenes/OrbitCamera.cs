using System.Numerics;
using Monolith.Core.Mathematics;

namespace Monolith.Core.Scenes;

/// <summary>
/// Blender-style orbit camera: it circles a target point.
/// Orbit = middle mouse drag, pan = Shift + middle drag, zoom = wheel.
///
/// Axes as in Blender (and NoorMesh): +Z is up, the floor is X by Y, and the front view
/// looks from −Y towards +Y. Angles are in radians.
/// </summary>
public sealed class OrbitCamera
{
    public Vector3 Target { get; set; } = Vector3.Zero;
    public float Distance { get; set; } = 8f;

    /// <summary>Turn around the vertical (Z) axis. 0 = looking from −Y (front), π/2 = from +X (right).</summary>
    public float Yaw { get; set; } = MathF.PI / 4f;

    /// <summary>Elevation above the floor: 0 = level, positive = looking down from above.</summary>
    public float Pitch { get; set; } = 0.5f;

    /// <summary>Orthographic (no perspective) instead of perspective. Numpad 5 toggles it.</summary>
    public bool Orthographic { get; set; }

    public float FieldOfView { get; set; } = 50f * MathF.PI / 180f;
    public float Near { get; set; } = 0.05f;
    public float Far { get; set; } = 1000f;

    public const float PitchLimit = 1.55f; // just shy of straight up/down, avoids a flipped view
    private const float MinDistance = 0.1f;
    private const float MaxDistance = 500f;

    public Vector3 Position
    {
        get
        {
            float cosPitch = MathF.Cos(Pitch);
            var offset = new Vector3(
                cosPitch * MathF.Sin(Yaw),
                -cosPitch * MathF.Cos(Yaw),
                MathF.Sin(Pitch));
            return Target + offset * Distance;
        }
    }

    public Matrix4x4 View => Matrix4x4.CreateLookAt(Position, Target, Vector3.UnitZ);

    /// <summary>Height of the visible area at the target's distance (also the orthographic view height).</summary>
    private float ViewHeightAtTarget => 2f * Distance * MathF.Tan(FieldOfView / 2f);

    public Matrix4x4 Projection(float aspect)
    {
        aspect = MathF.Max(aspect, 0.01f);
        if (!Orthographic)
            return Matrix4x4.CreatePerspectiveFieldOfView(FieldOfView, aspect, Near, Far);

        // Same framing as perspective at the target's distance, so toggling doesn't jump.
        // The near plane sits behind the camera so nothing gets clipped when zoomed in close.
        float h = ViewHeightAtTarget;
        return Matrix4x4.CreateOrthographic(h * aspect, h, -Far, Far);
    }

    /// <summary>An independent copy (e.g. to hand to a renderer on another thread).</summary>
    public OrbitCamera Clone() => (OrbitCamera)MemberwiseClone();

    /// <summary>Unit vector the camera looks along.</summary>
    public Vector3 Forward => Vector3.Normalize(Target - Position);

    /// <summary>
    /// The ray from the camera through a point in the viewport. Coordinates in any consistent
    /// unit (DIPs or pixels) with (0,0) at the top-left.
    /// </summary>
    public Ray ScreenRay(float x, float y, float width, float height)
    {
        float ndcX = 2f * x / width - 1f;
        float ndcY = 1f - 2f * y / height;
        Matrix4x4.Invert(View * Projection(width / height), out var inverse);

        // System.Numerics projections map depth to [0, 1]: 0 = near plane, 1 = far plane.
        var near = Vector4.Transform(new Vector4(ndcX, ndcY, 0f, 1f), inverse);
        var far = Vector4.Transform(new Vector4(ndcX, ndcY, 1f, 1f), inverse);
        var nearPoint = new Vector3(near.X, near.Y, near.Z) / near.W;
        var farPoint = new Vector3(far.X, far.Y, far.Z) / far.W;
        return new Ray(nearPoint, farPoint - nearPoint);
    }

    /// <summary>Where a world point lands in the viewport (same units as width/height), or null if behind the camera.</summary>
    public Vector2? WorldToScreen(Vector3 world, float width, float height)
    {
        var clip = Vector4.Transform(new Vector4(world, 1f), View * Projection(width / height));
        if (clip.W <= 1e-5f) return null;
        return new Vector2((clip.X / clip.W + 1f) * 0.5f * width, (1f - clip.Y / clip.W) * 0.5f * height);
    }

    /// <summary>
    /// World size that appears as <paramref name="pixels"/> tall at <paramref name="point"/>.
    /// Used to keep gizmos the same size on screen however far away they are.
    /// </summary>
    public float WorldSizeForPixels(Vector3 point, float pixels, float viewportHeight)
    {
        float viewHeight = Orthographic
            ? ViewHeightAtTarget
            : 2f * MathF.Max(Vector3.Dot(point - Position, Forward), Near) * MathF.Tan(FieldOfView / 2f);
        return pixels * viewHeight / MathF.Max(viewportHeight, 1f);
    }

    /// <summary>Rotate around the target. Deltas are in pixels.</summary>
    public void Orbit(float dxPixels, float dyPixels)
    {
        const float speed = 0.008f;
        Yaw -= dxPixels * speed;
        Pitch = Math.Clamp(Pitch + dyPixels * speed, -PitchLimit, PitchLimit);
    }

    /// <summary>Slide the target across the screen plane. Deltas in pixels, so the
    /// point under the cursor stays roughly under the cursor.</summary>
    public void Pan(float dxPixels, float dyPixels, float viewportHeightPixels)
    {
        if (viewportHeightPixels <= 0) return;

        float worldPerPixel = ViewHeightAtTarget / viewportHeightPixels;
        var forward = Forward;
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitZ));
        var up = Vector3.Cross(right, forward);

        Target += (-right * dxPixels + up * dyPixels) * worldPerPixel;
    }

    /// <summary>Positive steps move closer.</summary>
    public void Zoom(float steps)
    {
        Distance = Math.Clamp(Distance * MathF.Pow(0.85f, steps), MinDistance, MaxDistance);
    }

    /// <summary>Centre on a bounding box and back off far enough to see all of it.</summary>
    public void Frame(Vector3 min, Vector3 max)
    {
        Target = (min + max) / 2f;
        float radius = MathF.Max((max - min).Length() / 2f, 0.01f);
        Distance = Math.Clamp(radius / MathF.Sin(FieldOfView / 2f) * 1.6f, MinDistance, MaxDistance);
    }
}
