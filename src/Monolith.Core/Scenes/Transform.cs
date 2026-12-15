using System.Numerics;

namespace Monolith.Core.Scenes;

/// <summary>
/// Where an object is, how it's turned and how big it is. An immutable value: change it with
/// <c>with { Position = ... }</c>, which keeps undo snapshots trivially safe.
///
/// Rotation is stored as Euler angles in degrees because that's what people type into the
/// properties panel. Applied X, then Y, then Z, around the world axes.
/// Units: metres. Axes: right-handed, +Z up as in Blender; exporters convert to Noor Interchange's +Y up.
/// </summary>
public readonly record struct Transform(Vector3 Position, Vector3 RotationDegrees, Vector3 Scale)
{
    public static readonly Transform Identity = new(Vector3.Zero, Vector3.Zero, Vector3.One);

    public static Transform At(Vector3 position) => Identity with { Position = position };

    /// <summary>Local-to-world matrix (System.Numerics row-vector order: scale, rotate, translate).</summary>
    public Matrix4x4 Matrix
    {
        get
        {
            const float toRad = MathF.PI / 180f;
            var r = RotationDegrees * toRad;
            return Matrix4x4.CreateScale(Scale)
                   * Matrix4x4.CreateRotationX(r.X)
                   * Matrix4x4.CreateRotationY(r.Y)
                   * Matrix4x4.CreateRotationZ(r.Z)
                   * Matrix4x4.CreateTranslation(Position);
        }
    }
}
