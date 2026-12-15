using System.Numerics;
using Monolith.Core.Editing;
using Monolith.Core.Mathematics;
using Monolith.Core.Scenes;

namespace Monolith.Core.Tests;

public class EditingTests
{
    // A camera-ish ray: from high up and to the side, aimed at a point.
    private static Ray RayTo(Vector3 target) => new(new Vector3(10, 10, 10), target - new Vector3(10, 10, 10));

    [Fact]
    public void Axis_move_only_changes_that_axis_and_starts_without_jump()
    {
        var editor = Editor.WithDefaultScene();
        var cube = editor.Scene.Objects[0];
        var move = new MoveOperation(editor.Scene, RayTo(Vector3.Zero), -Vector3.UnitZ, axis: 0);

        move.Update(RayTo(Vector3.Zero));
        Assert.Equal(Vector3.Zero, cube.Transform.Position); // no jump at start

        move.Update(RayTo(new Vector3(3, 0, 0)));
        Assert.Equal(3f, cube.Transform.Position.X, 3);
        Assert.Equal(0f, cube.Transform.Position.Y, 3);
        Assert.Equal(0f, cube.Transform.Position.Z, 3);
    }

    [Fact]
    public void Snapping_rounds_to_whole_metres()
    {
        var editor = Editor.WithDefaultScene();
        var cube = editor.Scene.Objects[0];
        var move = new MoveOperation(editor.Scene, RayTo(Vector3.Zero), -Vector3.UnitZ, axis: 0);
        move.Update(RayTo(new Vector3(2.4f, 0, 0)), snap: 1f);
        Assert.Equal(2f, cube.Transform.Position.X, 3);
    }

    [Fact]
    public void Free_move_stays_in_the_view_plane()
    {
        var editor = Editor.WithDefaultScene();
        var cube = editor.Scene.Objects[0];
        var forward = -Vector3.UnitZ; // looking straight down -Z: view plane is XY
        var from = new Vector3(0, 0, 10);
        var move = new MoveOperation(editor.Scene, new Ray(from, -Vector3.UnitZ), forward);
        move.Update(new Ray(from, new Vector3(1, 0.5f, 0) - from));
        Assert.Equal(0f, cube.Transform.Position.Z, 3);
        Assert.True(cube.Transform.Position.X > 0.5f);
    }

    [Fact]
    public void Cancelled_move_restores_position_and_records_nothing()
    {
        var editor = Editor.WithDefaultScene();
        var cube = editor.Scene.Objects[0];
        var move = new MoveOperation(editor.Scene, RayTo(Vector3.Zero), -Vector3.UnitZ, axis: 2);
        move.Update(RayTo(new Vector3(0, 0, 4)));
        move.Cancel();
        Assert.Equal(Vector3.Zero, cube.Transform.Position);
        Assert.False(editor.Undo.CanUndo);
    }

    [Fact]
    public void Committed_move_can_be_undone_and_redone()
    {
        var editor = Editor.WithDefaultScene();
        var cube = editor.Scene.Objects[0];
        var move = new MoveOperation(editor.Scene, RayTo(Vector3.Zero), -Vector3.UnitZ, axis: 0);
        move.Update(RayTo(new Vector3(5, 0, 0)));
        Assert.True(move.Commit(editor.Undo));

        editor.Undo.Undo();
        Assert.Equal(Vector3.Zero, cube.Transform.Position);
        editor.Undo.Redo();
        Assert.Equal(5f, cube.Transform.Position.X, 3);
    }

    [Fact]
    public void Delete_and_undo_brings_object_and_selection_back()
    {
        var editor = Editor.WithDefaultScene();
        var cube = editor.Scene.Objects[0];
        editor.DeleteSelected();
        Assert.Empty(editor.Scene.Objects);

        editor.Undo.Undo();
        Assert.Same(cube, editor.Scene.Objects.Single());
        Assert.True(editor.Scene.IsSelected(cube));
        Assert.Same(cube, editor.Scene.Active);
    }

    [Fact]
    public void Duplicate_gets_Blender_style_name_and_becomes_selection()
    {
        var editor = Editor.WithDefaultScene();
        var copy = editor.DuplicateSelected().Single();
        Assert.Equal("Cube.001", copy.Name);
        Assert.Same(copy, editor.Scene.Active);
        Assert.Single(editor.Scene.Selected);

        var copy2 = editor.DuplicateSelected().Single();
        Assert.Equal("Cube.002", copy2.Name); // not "Cube.001.001"
    }

    [Fact]
    public void Shift_click_toggles_active_object_off()
    {
        var editor = Editor.WithDefaultScene();
        var a = editor.Scene.Objects[0];
        var b = editor.AddPrimitive(PrimitiveKind.Plane);

        editor.Scene.ToggleSelect(a);          // add a, a becomes active
        Assert.Equal(2, editor.Scene.Selected.Count);
        editor.Scene.ToggleSelect(a);          // a was active: deselect it
        Assert.False(editor.Scene.IsSelected(a));
        Assert.True(editor.Scene.IsSelected(b));
    }

    [Fact]
    public void Hiding_a_selected_object_deselects_it()
    {
        var editor = Editor.WithDefaultScene();
        var cube = editor.Scene.Objects[0];
        editor.SetVisible(cube, false);
        Assert.False(editor.Scene.IsSelected(cube));
        Assert.Null(editor.Scene.Active);
    }
}
