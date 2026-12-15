using System.Numerics;
using Monolith.Core.Editing;
using Monolith.Core.Scenes;

namespace Monolith.Core.Tests;

/// <summary>Blender's mouse map and keys: the 3D cursor, right-drag to move, snapping, pivots and view keys.</summary>
public class BlenderControlsTests
{
    private static readonly Vector2 Size = new(1000, 700);

    private static (ViewportController View, Editor Editor, SceneObject Cube) Setup()
    {
        var editor = Editor.WithDefaultScene();
        return (new ViewportController { Size = Size, Editor = editor }, editor, editor.Scene.Objects[0]);
    }

    private static Vector2 ScreenOf(ViewportController view, Vector3 p) => view.Camera.WorldToScreen(p, Size.X, Size.Y)!.Value;

    private static void Drag(ViewportController view, PointerButton button, Vector2 from, Vector2 to, bool release = true, InputModifiers mods = InputModifiers.None)
    {
        view.PointerMove(from, mods);
        view.PointerDown(from, button, mods);
        view.PointerMove(Vector2.Lerp(from, to, 0.5f), mods);
        view.PointerMove(to, mods);
        if (release) view.PointerUp(to, button);
    }

    private static void Click(ViewportController view, PointerButton button, Vector2 at, InputModifiers mods = InputModifiers.None)
    {
        view.PointerMove(at, mods);
        view.PointerDown(at, button, mods);
        view.PointerUp(at, button);
    }

    private static void Near(Vector3 expected, Vector3 actual, float tolerance = 1e-3f) =>
        Assert.True(Vector3.Distance(expected, actual) < tolerance, $"expected {expected}, got {actual}");

    // ----- 3D cursor ---------------------------------------------------------------------

    [Fact]
    public void Left_click_puts_the_cursor_on_the_surface_and_keeps_the_selection()
    {
        var (view, editor, cube) = Setup();
        view.ViewTop();
        Click(view, PointerButton.Left, ScreenOf(view, new(0.5f, 0.25f, 1)));
        Near(new(0.5f, 0.25f, 1), editor.Scene.Cursor); // on top of the cube
        Assert.True(editor.Scene.IsSelected(cube));
        Assert.False(editor.Undo.CanUndo); // placing the cursor isn't an undo step
    }

    [Fact]
    public void Left_click_off_every_object_keeps_the_cursors_depth()
    {
        var (view, editor, _) = Setup();
        editor.Scene.SetCursor(new(0, 0, 2));
        view.ViewTop();
        Click(view, PointerButton.Left, ScreenOf(view, new(3, -2, 2)));
        Near(new(3, -2, 2), editor.Scene.Cursor);
    }

    [Fact]
    public void Selecting_with_left_puts_the_cursor_on_shift_right_drag()
    {
        var (view, editor, _) = Setup();
        view.SelectWithRight = false;
        view.ViewTop();
        Drag(view, PointerButton.Right, ScreenOf(view, new(3, 0, 0)), ScreenOf(view, new(3, 2, 0)), mods: InputModifiers.Shift);
        Near(new(3, 2, 0), editor.Scene.Cursor);
    }

    [Fact]
    public void New_objects_appear_at_the_cursor_and_Shift_C_resets_it()
    {
        var (view, editor, _) = Setup();
        editor.Scene.SetCursor(new(4, 5, 6));
        Assert.Equal(new Vector3(4, 5, 6), editor.AddPrimitive(PrimitiveKind.Cube).Transform.Position);
        view.KeyDown(ViewportKey.C, InputModifiers.Shift);
        Assert.Equal(Vector3.Zero, editor.Scene.Cursor);
    }

    [Fact]
    public void Undo_leaves_the_cursor_alone()
    {
        var (_, editor, _) = Setup();
        editor.AddPrimitive(PrimitiveKind.Plane);
        editor.Scene.SetCursor(new(1, 2, 3));
        editor.Undo.Undo();
        Assert.Equal(new Vector3(1, 2, 3), editor.Scene.Cursor);
    }

    [Fact]
    public void Snap_menu_actions()
    {
        var (_, editor, cube) = Setup();
        var other = editor.AddPrimitive(PrimitiveKind.Cube, new(4, 2, 0));
        editor.Scene.SetSelection([cube, other], other);

        editor.CursorToSelected();
        Assert.Equal(new Vector3(2, 1, 0), editor.Scene.Cursor);
        editor.CursorToActive();
        Assert.Equal(new Vector3(4, 2, 0), editor.Scene.Cursor);

        editor.Scene.SetCursor(new(10.4f, 0.6f, 0));
        editor.CursorToGrid();
        Assert.Equal(new Vector3(10, 1, 0), editor.Scene.Cursor);

        editor.SelectionToCursor(keepOffset: true);
        Assert.Equal(new Vector3(8, 0, 0), cube.Transform.Position);
        Assert.Equal(new Vector3(12, 2, 0), other.Transform.Position);
        editor.SelectionToCursor(keepOffset: false);
        Assert.Equal(cube.Transform.Position, other.Transform.Position);
    }

    // ----- Right button ------------------------------------------------------------------

    [Fact]
    public void Right_drag_selects_and_moves_what_is_under_the_mouse()
    {
        var (view, editor, cube) = Setup();
        var other = editor.AddPrimitive(PrimitiveKind.Cube, new(5, 0, 0)); // selected, not the cube
        view.ViewTop();
        view.FrameAll();
        Drag(view, PointerButton.Right, ScreenOf(view, Vector3.Zero), ScreenOf(view, new(0, 3, 0)));
        Near(new(0, 3, 0), cube.Transform.Position, 0.01f);
        Assert.Equal(new Vector3(5, 0, 0), other.Transform.Position);
        Assert.False(view.IsBusy); // letting go confirms
    }

    [Fact]
    public void Right_drag_on_a_selected_object_moves_the_whole_selection_and_a_click_narrows_it()
    {
        var (view, editor, cube) = Setup();
        var other = editor.AddPrimitive(PrimitiveKind.Cube, new(5, 0, 0));
        editor.Scene.SelectAll();
        view.ViewTop();
        view.FrameAll();
        Drag(view, PointerButton.Right, ScreenOf(view, Vector3.Zero), ScreenOf(view, new(0, 3, 0)));
        Near(new(5, 3, 0), other.Transform.Position, 0.01f);

        Click(view, PointerButton.Right, ScreenOf(view, cube.Transform.Position));
        Assert.Equal([cube], editor.Scene.Selected);
    }

    [Fact]
    public void Right_drag_on_empty_space_moves_nothing()
    {
        var (view, _, cube) = Setup();
        Drag(view, PointerButton.Right, new(20, 20), new(200, 200));
        Assert.Equal(Vector3.Zero, cube.Transform.Position);
        Assert.False(view.IsBusy);
    }

    [Fact]
    public void Clicking_again_selects_the_object_behind()
    {
        var (view, editor, cube) = Setup();
        var below = editor.AddPrimitive(PrimitiveKind.Cube, new(0, 0, -4));
        view.ViewTop();
        var at = ScreenOf(view, Vector3.Zero);
        Click(view, PointerButton.Right, at);
        Assert.Same(cube, editor.Scene.Active);
        Click(view, PointerButton.Right, at);
        Assert.Same(below, editor.Scene.Active);
        Click(view, PointerButton.Right, at);
        Assert.Same(cube, editor.Scene.Active);
    }

    [Fact]
    public void Selecting_is_an_undo_step()
    {
        var (view, editor, cube) = Setup();
        Click(view, PointerButton.Right, new(20, 20));
        Assert.Empty(editor.Scene.Selected);
        editor.Undo.Undo();
        Assert.Equal([cube], editor.Scene.Selected);
    }

    // ----- Left drag, tools, B -----------------------------------------------------------

    [Fact]
    public void Left_drag_with_the_move_tool_moves_from_anywhere_and_right_cancels()
    {
        var (view, _, cube) = Setup();
        view.ViewTop();
        view.Tool = ViewportTool.Move;
        Drag(view, PointerButton.Left, ScreenOf(view, new(3, 3, 0)), ScreenOf(view, new(4, 3, 0)));
        Near(new(1, 0, 0), cube.Transform.Position, 0.01f);

        Drag(view, PointerButton.Left, ScreenOf(view, new(3, 3, 0)), ScreenOf(view, new(4, 3, 0)), release: false);
        view.PointerDown(ScreenOf(view, new(4, 3, 0)), PointerButton.Right, InputModifiers.None);
        Near(new(1, 0, 0), cube.Transform.Position, 0.01f);
    }

    [Fact]
    public void B_then_drag_box_selects_even_with_another_tool()
    {
        var (view, editor, cube) = Setup();
        editor.Scene.ClearSelection();
        view.Tool = ViewportTool.Move;
        view.KeyDown(ViewportKey.B, InputModifiers.None);
        Drag(view, PointerButton.Left, new(10, 10), new(990, 690));
        Assert.Equal([cube], editor.Scene.Selected);
        view.KeyDown(ViewportKey.B, InputModifiers.None);
        Drag(view, PointerButton.Left, new(10, 10), new(990, 690), mods: InputModifiers.Shift);
        Assert.Empty(editor.Scene.Selected);
    }

    // ----- During a transform ------------------------------------------------------------

    [Fact]
    public void An_axis_key_cycles_global_local_free()
    {
        var (view, _, _) = Setup();
        view.KeyDown(ViewportKey.G, InputModifiers.None);
        view.KeyDown(ViewportKey.X, InputModifiers.None);
        Assert.Equal((0, false), (view.Operation!.Axis, view.Operation.Local));
        view.KeyDown(ViewportKey.X, InputModifiers.None);
        Assert.Equal((0, true), (view.Operation.Axis, view.Operation.Local));
        view.KeyDown(ViewportKey.X, InputModifiers.None);
        Assert.Equal(TransformConstraint.Free, view.Operation.Constraint);
        view.KeyDown(ViewportKey.Z, InputModifiers.None);
        view.KeyDown(ViewportKey.C, InputModifiers.None);
        Assert.Equal(TransformConstraint.Free, view.Operation.Constraint);
    }

    [Fact]
    public void Ctrl_steps_by_a_metre_with_Shift_a_tenth_and_the_magnet_swaps_Ctrl()
    {
        var (view, _, cube) = Setup();
        view.ViewTop();
        view.PointerMove(ScreenOf(view, Vector3.Zero), InputModifiers.None);
        view.KeyDown(ViewportKey.G, InputModifiers.None);
        view.PointerMove(ScreenOf(view, new(2.34f, 0, 0)), InputModifiers.Ctrl);
        Near(new(2, 0, 0), cube.Transform.Position);
        view.KeyDown(ViewportKey.Shift, InputModifiers.Ctrl | InputModifiers.Shift);
        Near(new(2.3f, 0, 0), cube.Transform.Position);
        view.KeyUp(ViewportKey.Shift, InputModifiers.Ctrl);
        view.KeyDown(ViewportKey.Escape, InputModifiers.None);

        view.KeyDown(ViewportKey.Tab, InputModifiers.Shift);
        Assert.True(view.Snapping);
        view.PointerMove(ScreenOf(view, Vector3.Zero), InputModifiers.None);
        view.KeyDown(ViewportKey.G, InputModifiers.None);
        view.PointerMove(ScreenOf(view, new(2.34f, 0, 0)), InputModifiers.None);
        Near(new(2, 0, 0), cube.Transform.Position);
        view.KeyDown(ViewportKey.Ctrl, InputModifiers.Ctrl);
        Near(new(2.34f, 0, 0), cube.Transform.Position, 0.01f);
    }

    [Fact]
    public void Shift_slows_the_mouse_from_where_it_is()
    {
        var (view, _, cube) = Setup();
        view.ViewTop();
        view.PointerMove(ScreenOf(view, Vector3.Zero), InputModifiers.None);
        view.KeyDown(ViewportKey.G, InputModifiers.None);
        view.PointerMove(ScreenOf(view, new(1, 0, 0)), InputModifiers.None);
        view.KeyDown(ViewportKey.Shift, InputModifiers.Shift);
        Near(new(1, 0, 0), cube.Transform.Position, 0.01f); // no jump
        view.PointerMove(ScreenOf(view, new(2, 0, 0)), InputModifiers.Shift);
        Near(new(1.1f, 0, 0), cube.Transform.Position, 0.01f);
    }

    [Fact]
    public void Scaling_past_the_pivot_mirrors()
    {
        var (view, _, cube) = Setup();
        var pivot = ScreenOf(view, Vector3.Zero);
        view.PointerMove(pivot + new Vector2(100, 0), InputModifiers.None);
        view.KeyDown(ViewportKey.S, InputModifiers.None);
        view.PointerMove(pivot - new Vector2(50, 0), InputModifiers.None);
        Near(new(-0.5f), cube.Transform.Scale);
    }

    [Fact]
    public void R_twice_rolls_like_a_trackball()
    {
        var (view, _, cube) = Setup();
        view.ViewFront();
        view.PointerMove(new(600, 300), InputModifiers.None);
        view.KeyDown(ViewportKey.R, InputModifiers.None);
        view.KeyDown(ViewportKey.R, InputModifiers.None);
        Assert.True(((RotateOperation)view.Operation!).Trackball);
        // Moving right turns the front to the right: counter-clockwise seen from above.
        view.PointerMove(new(600 + 50 * MathF.PI, 300), InputModifiers.None);
        Near(new(0, 0, 90), cube.Transform.RotationDegrees, 0.1f);
    }

    [Fact]
    public void Duplicate_and_move_is_one_undo_step_and_cancelling_keeps_the_copy()
    {
        var (view, editor, _) = Setup();
        view.KeyDown(ViewportKey.D, InputModifiers.Shift);
        foreach (var k in new[] { ViewportKey.X, ViewportKey.D3, ViewportKey.Enter }) view.KeyDown(k, InputModifiers.None);
        Assert.Equal(new Vector3(3, 0, 0), editor.Scene.Active!.Transform.Position);
        editor.Undo.Undo();
        Assert.Single(editor.Scene.Objects);
        editor.Undo.Redo();
        Assert.Equal(new Vector3(3, 0, 0), editor.Scene.Active!.Transform.Position);

        view.KeyDown(ViewportKey.D, InputModifiers.Shift);
        view.KeyDown(ViewportKey.Escape, InputModifiers.None);
        Assert.Equal(3, editor.Scene.Objects.Count);
    }

    // ----- Keys --------------------------------------------------------------------------

    [Fact]
    public void Keys_open_Blenders_menus()
    {
        var (view, editor, _) = Setup();
        var opened = new List<ViewportMenu>();
        view.MenuRequested += (menu, _) => opened.Add(menu);
        view.KeyDown(ViewportKey.A, InputModifiers.Shift);
        view.KeyDown(ViewportKey.S, InputModifiers.Shift);
        view.KeyDown(ViewportKey.Period, InputModifiers.None);
        view.KeyDown(ViewportKey.Z, InputModifiers.None);
        view.KeyDown(ViewportKey.A, InputModifiers.Ctrl);
        view.KeyDown(ViewportKey.W, InputModifiers.None);
        view.KeyDown(ViewportKey.X, InputModifiers.None);
        Assert.Equal([ViewportMenu.Add, ViewportMenu.SnapPie, ViewportMenu.PivotPie, ViewportMenu.ShadingPie,
            ViewportMenu.Apply, ViewportMenu.Context, ViewportMenu.Delete], opened);
        Assert.Single(editor.Scene.Objects); // X only asks
        view.KeyDown(ViewportKey.Delete, InputModifiers.None);
        Assert.Empty(editor.Scene.Objects);
    }

    [Fact]
    public void A_twice_quickly_deselects_but_slowly_does_not()
    {
        var (view, editor, _) = Setup();
        long now = 1000;
        view.Clock = () => now;
        view.KeyDown(ViewportKey.A, InputModifiers.None);
        now += 100;
        view.KeyDown(ViewportKey.A, InputModifiers.None);
        Assert.Empty(editor.Scene.Selected);
        now += 1000;
        view.KeyDown(ViewportKey.A, InputModifiers.None);
        now += 1000;
        view.KeyDown(ViewportKey.A, InputModifiers.None);
        Assert.Single(editor.Scene.Selected);
    }

    [Fact]
    public void Numpad_orbits_in_15_degree_steps_towards_the_right_and_top_views()
    {
        var (view, _, _) = Setup();
        view.ViewFront();
        for (int i = 0; i < 6; i++) view.KeyDown(ViewportKey.Numpad6, InputModifiers.None);
        Near(-Vector3.UnitX, view.Camera.Forward); // the right view looks from +X
        view.ViewFront();
        for (int i = 0; i < 6; i++) view.KeyDown(ViewportKey.Numpad8, InputModifiers.None);
        Near(-Vector3.UnitZ, view.Camera.Forward);
        Near(Vector3.UnitY, view.Camera.ScreenAxes.Up);
    }

    [Fact]
    public void Orbiting_goes_over_the_top_without_stopping()
    {
        var (view, _, cube) = Setup();
        view.ViewFront();
        Drag(view, PointerButton.Middle, new(500, 100), new(500, 600)); // 500 px = 200°
        Assert.True(view.Camera.UpsideDown);
        // Everything still lines up: the cube is where it's drawn.
        Click(view, PointerButton.Right, ScreenOf(view, Vector3.Zero));
        Assert.Same(cube, view.Editor!.Scene.Active);
    }
}
