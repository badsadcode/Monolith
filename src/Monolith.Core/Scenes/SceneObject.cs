using Monolith.Core.Geometry;

namespace Monolith.Core.Scenes;

/// <summary>
/// One thing in the scene: a named mesh placed somewhere.
/// Several objects may share the same <see cref="Mesh"/> (duplicates do), so meshes are
/// treated as read-only data; per-object state lives here.
/// </summary>
public sealed class SceneObject
{
    private static int _nextId;

    public SceneObject(string name, Mesh mesh, Transform transform)
    {
        Id = Interlocked.Increment(ref _nextId);
        Name = name;
        Mesh = mesh;
        Transform = transform;
    }

    /// <summary>Unique for the lifetime of the process; stable across undo/redo.</summary>
    public int Id { get; }

    public string Name { get; set; }
    public Mesh Mesh { get; set; }
    public Transform Transform { get; set; }
    public bool Visible { get; set; } = true;

    public override string ToString() => Name;
}
