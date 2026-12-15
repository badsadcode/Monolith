using System.Globalization;
using System.Numerics;
using Monolith.Core.Mathematics;
using Monolith.Core.Scenes;

namespace Monolith.Core.Editing;

/// <summary>The three transforms, on G, R and S.</summary>
public enum TransformKind { Move, Rotate, Scale }

/// <summary>How a transform is held: free, to one axis, or to the plane leaving one axis out.</summary>
public enum TransformConstraint { Free, Axis, Plane }

/// <summary>Where the mouse is, in every form an operation may need. Screen positions have a top-left origin.</summary>
/// <param name="Ray">The ray through the mouse.</param>
/// <param name="Mouse">The mouse on screen.</param>
/// <param name="PivotOnScreen">The operation's pivot on screen.</param>
/// <param name="Steps">Move in round steps (Ctrl, or snapping switched on).</param>
/// <param name="Fine">Shift is held: steps are smaller too.</param>
public readonly record struct PointerSample(Ray Ray, Vector2 Mouse, Vector2 PivotOnScreen, bool Steps, bool Fine = false);

/// <summary>A guide line showing what a transform is held to.</summary>
public readonly record struct GuideLine(Vector3 Through, Vector3 Direction, int Axis);

/// <summary>
/// One interactive transform in progress (move, rotate or scale): started by a key, a drag or a
/// gizmo handle, fed the mouse every frame, then committed or cancelled. This base holds what the
/// three share: the objects and where they started, axis locks, typed numbers, undo and cancel.
/// Every update is worked out from the starting transforms, so errors never build up.
///
/// The behaviour, including the numbers that come out, is Blender's: see BlenderParityTests.
/// </summary>
public abstract class TransformOperation
{
    protected static readonly string[] AxisNames = ["X", "Y", "Z"];

    /// <summary>One object being transformed, how it started, and the point it turns and scales about.</summary>
    protected readonly record struct Item(SceneObject Object, Transform Start, Vector3 Pivot);

    private readonly Scene _scene;
    private readonly Matrix4x4 _activeRotation;

    protected TransformOperation(Scene scene)
    {
        _scene = scene;
        Before = scene.Capture();
        Pivot = scene.SelectionPivot() ?? Vector3.Zero;
        bool individual = scene.PivotPoint == PivotPoint.IndividualOrigins;
        Items = scene.SelectedInOrder.Select(o => new Item(o, o.Transform, individual ? o.Transform.Position : Pivot)).ToList();
        var reference = scene.Active is { } a && scene.IsSelected(a) ? a : Items.Select(i => i.Object).LastOrDefault();
        _activeRotation = reference?.Transform.RotationMatrix ?? Matrix4x4.Identity;
    }

    protected IReadOnlyList<Item> Items { get; }

    public abstract TransformKind Kind { get; }

    /// <summary>State before the operation started, for undo.</summary>
    public Scene.State Before { get; }

    /// <summary>What the mouse turns and scales about (the pivot point setting).</summary>
    public Vector3 Pivot { get; }

    public TransformConstraint Constraint { get; protected set; }

    /// <summary>The axis (0 = X, 1 = Y, 2 = Z) held to, or left out of the plane. Meaningless when free.</summary>
    public int ConstraintAxis { get; protected set; }

    /// <summary>The held axis is the object's own (X pressed twice) instead of the world's.</summary>
    public bool Local { get; private set; }

    /// <summary>Axis index when held to a single axis, else null.</summary>
    public int? Axis => Constraint == TransformConstraint.Axis ? ConstraintAxis : null;

    /// <summary>Numbers typed so far, one per field (Tab goes to the next); null = not typed.</summary>
    protected float?[] Typed { get; private set; } = [];

    protected bool HasTyped => Typed.Any(v => v is not null);

    /// <summary>How many numbers can be typed right now (X, Y and Z of a free move, for instance).</summary>
    public virtual int FieldCount => Constraint switch
    {
        TransformConstraint.Axis => 1,
        TransformConstraint.Plane => 2,
        _ => 3,
    };

    public static Vector3 AxisVector(int axis) => axis switch
    {
        0 => Vector3.UnitX,
        1 => Vector3.UnitY,
        _ => Vector3.UnitZ,
    };

    /// <summary>Follow the mouse.</summary>
    public abstract void Update(in PointerSample pointer);

    /// <summary>What it's doing right now, for the status line. <paramref name="typed"/> is the text typed so far, per field.</summary>
    public abstract string Describe(IReadOnlyList<string> typed, int field);

    /// <summary>What a typed number means, for the status line.</summary>
    public abstract string TypedUnit { get; }

    /// <summary>X/Y/Z pressed: the world axis, pressed again the object's own axis, a third time free (Blender).</summary>
    public void ToggleAxis(int axis) => Cycle(TransformConstraint.Axis, axis);

    /// <summary>Shift+X/Y/Z pressed: the plane leaving that axis out, cycling the same way.</summary>
    public virtual void TogglePlane(int axis) => Cycle(TransformConstraint.Plane, axis);

    private void Cycle(TransformConstraint constraint, int axis)
    {
        if (Constraint != constraint || ConstraintAxis != axis) Hold(constraint, axis, local: false);
        else if (!Local) Hold(constraint, axis, local: true);
        else Free();
    }

    /// <summary>Hold to an axis or plane without cycling (the middle-button pick).</summary>
    public void Hold(TransformConstraint constraint, int axis, bool local = false)
    {
        if (Constraint == constraint && ConstraintAxis == axis && Local == local) return;
        Constraint = constraint;
        ConstraintAxis = axis;
        Local = local;
        ConstraintChanged();
        Apply();
    }

    /// <summary>Drop any constraint (C, or a middle click).</summary>
    public void Free() => Hold(TransformConstraint.Free, ConstraintAxis);

    /// <summary>Numbers typed during the operation; all null goes back to the mouse.</summary>
    public void SetTyped(IReadOnlyList<float?> values)
    {
        Typed = [.. values];
        Apply();
    }

    /// <summary>Keep the result; returns false (and records no undo step) if nothing changed.</summary>
    public bool Commit(UndoStack undo)
    {
        if (Items.All(o => o.Object.Transform == o.Start)) return false;
        undo.Record(Items.Count == 1 ? $"{Kind} {Items[0].Object.Name}" : $"{Kind} {Items.Count} objects", Before);
        return true;
    }

    /// <summary>Put everything back where it was.</summary>
    public void Cancel() => SetTransforms(item => item.Start);

    /// <summary>The lines to draw while held to an axis or plane: through the pivot, or through each object for its own axes.</summary>
    public IReadOnlyList<GuideLine> GuideLines
    {
        get
        {
            if (Constraint == TransformConstraint.Free) return [];
            var axes = Enumerable.Range(0, 3).Where(Allows);
            return Local
                ? [.. axes.SelectMany(a => Items.Select(i => new GuideLine(i.Start.Position, Vector3.TransformNormal(AxisVector(a), i.Start.RotationMatrix), a)))]
                : [.. axes.Select(a => new GuideLine(Pivot, AxisVector(a), a))];
        }
    }

    protected virtual void ConstraintChanged() { }

    /// <summary>Work out every object's transform from its start and the current amount.</summary>
    protected abstract void Apply();

    protected void SetTransforms(Func<Item, Transform> change)
    {
        foreach (var item in Items) item.Object.Transform = change(item);
        _scene.NotifyTransformsChanged();
    }

    /// <summary>The axes an object is held to: its own (rows X, Y, Z) when <see cref="Local"/>, else the world's.</summary>
    protected Matrix4x4 AxesOf(in Item item) => Local ? item.Start.RotationMatrix : Matrix4x4.Identity;

    /// <summary>The axes the mouse is followed along: the active object's own when <see cref="Local"/>.</summary>
    protected Vector3 MouseAxis(int axis) => Vector3.TransformNormal(AxisVector(axis), Local ? _activeRotation : Matrix4x4.Identity);

    /// <summary>Whether the constraint lets this axis change.</summary>
    protected bool Allows(int axis) => Constraint switch
    {
        TransformConstraint.Axis => axis == ConstraintAxis,
        TransformConstraint.Plane => axis != ConstraintAxis,
        _ => true,
    };

    /// <summary>" along global X", " in the local XY plane", or "" when free.</summary>
    protected string ConstraintText
    {
        get
        {
            string space = Local ? "local" : "global";
            return Constraint switch
            {
                TransformConstraint.Axis => $" along {space} {AxisNames[ConstraintAxis]}",
                TransformConstraint.Plane => $" in the {space} {string.Concat(AxisNames.Where((_, i) => i != ConstraintAxis))} plane",
                _ => "",
            };
        }
    }

    /// <summary>A field for the status line: "[1.5|]" while it's being typed, else the current value.</summary>
    protected static string Field(IReadOnlyList<string> typed, int field, int index, float value, string format)
    {
        bool typing = typed.Any(t => t.Length > 0);
        string text = index < typed.Count ? typed[index] : "";
        if (typing && index == field) return $"[{text}|]";
        return typing && text.Length > 0 ? text : value.ToString(format, CultureInfo.InvariantCulture);
    }
}
