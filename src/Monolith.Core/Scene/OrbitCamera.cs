using System.Numerics;

namespace Monolith.Core.Scene;

/// <summary>
/// Blender-style orbit camera: it circles a target point.
/// Orbit = middle mouse drag, pan = Shift + middle drag, zoom = wheel.
/// Angles are in radians. +Y is up.
/// </summary>
public sealed class OrbitCamera
{
    public Vector3 Target { get; set; } = Vector3.Zero;
    public float Distance { get; set; } = 8f;

    /// <summary>Rotation around the Y axis.</summary>
    public float Yaw { get; set; } = MathF.PI / 4f;

    /// <summary>Elevation above the ground plane.</summary>
    public float Pitch { get; set; } = 0.5f;

    public float FieldOfView { get; set; } = 50f * MathF.PI / 180f;
    public float Near { get; set; } = 0.05f;
    public float Far { get; set; } = 1000f;

    private const float PitchLimit = 1.55f; // just shy of straight up/down, avoids a flipped view
    private const float MinDistance = 0.1f;
    private const float MaxDistance = 500f;

    public Vector3 Position
    {
        get
        {
            float cosPitch = MathF.Cos(Pitch);
            var offset = new Vector3(
                cosPitch * MathF.Sin(Yaw),
                MathF.Sin(Pitch),
                cosPitch * MathF.Cos(Yaw));
            return Target + offset * Distance;
        }
    }

    public Matrix4x4 View => Matrix4x4.CreateLookAt(Position, Target, Vector3.UnitY);

    public Matrix4x4 Projection(float aspect) =>
        Matrix4x4.CreatePerspectiveFieldOfView(FieldOfView, MathF.Max(aspect, 0.01f), Near, Far);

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

        float worldPerPixel = 2f * Distance * MathF.Tan(FieldOfView / 2f) / viewportHeightPixels;
        var forward = Vector3.Normalize(Target - Position);
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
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
