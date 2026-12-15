using System.Globalization;

namespace Monolith.Core.Editing;

/// <summary>The keys the viewport reacts to. The UI layer maps its own key type onto these.</summary>
public enum ViewportKey
{
    Other,
    A, B, C, D, G, H, I, N, R, S, T, W, X, Y, Z,
    Delete, Backspace, Enter, Space, Escape, Tab, Home, F1, F2, Ctrl, Shift,
    D0, D1, D2, D3, D4, D5, D6, D7, D8, D9, Period, Minus,
    Numpad0, Numpad1, Numpad2, Numpad3, Numpad4, Numpad5, Numpad6, Numpad7, Numpad8, Numpad9, NumpadDecimal, NumpadMinus, NumpadPlus,
}

/// <summary>
/// The keyboard half of the viewport: Blender's Object Mode keys.
///
/// G / R / S ................ move / rotate / scale. Then: X/Y/Z hold to the world's axis, again the
///                            object's own axis, again free; Shift+X/Y/Z a plane; C frees; hold the
///                            middle button and move towards an axis to pick it; type exact amounts
///                            (Tab: next axis); Ctrl steps (1 m, 5°, 0.1); Shift fine (and a tenth
///                            of the steps); R again trackball; another of G/R/S switches to it;
///                            left / Enter / Space confirms, right / Esc cancels
/// Shift+A add · Shift+D duplicate · X delete (asks) · Delete delete · Ctrl+A apply · W context menu
/// Alt+G/R/S ................ clear location / rotation / scale
/// A / Alt+A or A twice / Ctrl+I  select all / none / invert · B box select
/// H / Alt+H / Shift+H ...... hide selected / show all / hide others
/// Shift+S snap pie · . pivot point pie · Shift+Tab snapping · Z shading pie · Shift+Z wireframe
/// Numpad 1/3/7 front/right/top (Ctrl: opposite) · 5 ortho · 2/4/6/8 orbit 15° (Ctrl: pan) · 9 opposite
/// Numpad + − zoom · Numpad . frame selected · Home frame all · Shift+C reset the 3D cursor and frame all
/// T toolbar · N side panel · F2 rename · F1 shortcuts
/// </summary>
public sealed partial class ViewportController
{
    private const long DoubleTapMilliseconds = 350;

    private bool _ctrlDown;
    private bool _fine;
    private string[] _typed = [""];
    private int _typedField;
    private long _lastSelectAllTime = long.MinValue / 2;

    /// <summary>The time in milliseconds, replaceable in tests.</summary>
    public Func<long> Clock { get; set; } = () => Environment.TickCount64;

    /// <summary>Returns true if the key was used.</summary>
    public bool KeyDown(ViewportKey key, InputModifiers mods)
    {
        _ctrlDown = mods.HasFlag(InputModifiers.Ctrl) || key == ViewportKey.Ctrl;
        if (key == ViewportKey.F1) { HelpRequested?.Invoke(); return true; }
        if (_editor is null) return false;
        if (IsBusy) return TransformKey(key, mods);
        if (key == ViewportKey.Escape && (_boxArmed || _interaction == Interaction.BoxSelect))
        {
            CancelInteraction();
            Invalidate();
            return true;
        }
        return mods switch
        {
            InputModifiers.None => PlainKey(key),
            InputModifiers.Shift => ShiftKey(key),
            InputModifiers.Ctrl => CtrlKey(key),
            InputModifiers.Alt => AltKey(key),
            _ => false,
        };
    }

    private bool PlainKey(ViewportKey key)
    {
        switch (key)
        {
            case ViewportKey.G: Begin(TransformKind.Move); return true;
            case ViewportKey.R: Begin(TransformKind.Rotate); return true;
            case ViewportKey.S: Begin(TransformKind.Scale); return true;
            case ViewportKey.A: SelectAllOrNone(); return true;
            case ViewportKey.B:
                _boxArmed = true;
                StatusChanged?.Invoke("Box select      drag with the left button   ·   Shift: take away   ·   Right/Esc: cancel");
                return true;
            case ViewportKey.X:
                if (_editor!.Scene.Selected.Count > 0) MenuRequested?.Invoke(ViewportMenu.Delete, _mouse);
                return true;
            case ViewportKey.Delete: _editor!.DeleteSelected(); return true;
            case ViewportKey.H: _editor!.HideSelected(); return true;
            case ViewportKey.W: MenuRequested?.Invoke(ViewportMenu.Context, _mouse); return true;
            case ViewportKey.Z: MenuRequested?.Invoke(ViewportMenu.ShadingPie, _mouse); return true;
            case ViewportKey.Period: MenuRequested?.Invoke(ViewportMenu.PivotPie, _mouse); return true;
            case ViewportKey.T: ToolbarToggled?.Invoke(); return true;
            case ViewportKey.N: SidebarToggled?.Invoke(); return true;
            case ViewportKey.F2: RenameRequested?.Invoke(); return true;
            case ViewportKey.Home: FrameAll(); return true;
            case ViewportKey.NumpadDecimal: FrameSelected(); return true;
            case ViewportKey.Numpad1: ViewFront(); return true;
            case ViewportKey.Numpad3: ViewRight(); return true;
            case ViewportKey.Numpad7: ViewTop(); return true;
            case ViewportKey.Numpad5: ToggleOrthographic(); return true;
            case ViewportKey.Numpad2: OrbitBy(0, -15); return true;
            case ViewportKey.Numpad8: OrbitBy(0, 15); return true;
            case ViewportKey.Numpad4: OrbitBy(-15, 0); return true;
            case ViewportKey.Numpad6: OrbitBy(15, 0); return true;
            case ViewportKey.Numpad9: OrbitBy(180, 0); return true;
            case ViewportKey.NumpadPlus: Wheel(1); return true;
            case ViewportKey.NumpadMinus: Wheel(-1); return true;
            default: return false;
        }
    }

    private bool ShiftKey(ViewportKey key)
    {
        switch (key)
        {
            case ViewportKey.A: MenuRequested?.Invoke(ViewportMenu.Add, _mouse); return true;
            case ViewportKey.C: ResetCursorAndFrameAll(); return true;
            case ViewportKey.D: DuplicateAndMove(); return true;
            case ViewportKey.H: _editor!.HideUnselected(); return true;
            case ViewportKey.S: MenuRequested?.Invoke(ViewportMenu.SnapPie, _mouse); return true;
            case ViewportKey.Z: WireframeToggled?.Invoke(); return true;
            case ViewportKey.Tab: ToggleSnapping(); return true;
            default: return false;
        }
    }

    private bool CtrlKey(ViewportKey key)
    {
        const float panPixels = 25f;
        switch (key)
        {
            case ViewportKey.A: MenuRequested?.Invoke(ViewportMenu.Apply, _mouse); return true;
            case ViewportKey.I: _editor!.ChangeSelection(s => s.InvertSelection()); return true;
            case ViewportKey.Numpad1: ViewFront(opposite: true); return true;
            case ViewportKey.Numpad3: ViewRight(opposite: true); return true;
            case ViewportKey.Numpad7: ViewTop(opposite: true); return true;
            case ViewportKey.Numpad2: Camera.Pan(0, -panPixels, Size.Y); Invalidate(); return true;
            case ViewportKey.Numpad8: Camera.Pan(0, panPixels, Size.Y); Invalidate(); return true;
            case ViewportKey.Numpad4: Camera.Pan(panPixels, 0, Size.Y); Invalidate(); return true;
            case ViewportKey.Numpad6: Camera.Pan(-panPixels, 0, Size.Y); Invalidate(); return true;
            default: return false;
        }
    }

    private bool AltKey(ViewportKey key)
    {
        switch (key)
        {
            case ViewportKey.A: _editor!.ChangeSelection(s => s.ClearSelection()); return true;
            case ViewportKey.G: _editor!.ClearLocation(); return true;
            case ViewportKey.R: _editor!.ClearRotation(); return true;
            case ViewportKey.S: _editor!.ClearScale(); return true;
            case ViewportKey.H: _editor!.RevealAll(); return true;
            default: return false;
        }
    }

    /// <summary>A selects all; tapped twice quickly, none.</summary>
    private void SelectAllOrNone()
    {
        long now = Clock();
        bool twice = now - _lastSelectAllTime < DoubleTapMilliseconds;
        _lastSelectAllTime = twice ? long.MinValue / 2 : now;
        _editor!.ChangeSelection(s => { if (twice) s.ClearSelection(); else s.SelectAll(); });
    }

    public void KeyUp(ViewportKey key, InputModifiers mods)
    {
        bool ctrl = mods.HasFlag(InputModifiers.Ctrl) && key != ViewportKey.Ctrl;
        bool fine = _fine && key != ViewportKey.Shift;
        if (ctrl == _ctrlDown && fine == _fine) return;
        _ctrlDown = ctrl;
        _fine = fine;
        UpdateOperation();
    }

    private bool TransformKey(ViewportKey key, InputModifiers mods)
    {
        bool shift = mods.HasFlag(InputModifiers.Shift);
        switch (key)
        {
            case ViewportKey.X or ViewportKey.Y or ViewportKey.Z:
                if (shift) Operation!.TogglePlane(key - ViewportKey.X);
                else Operation!.ToggleAxis(key - ViewportKey.X);
                KeepFirstNumber(); // "G 2 X" means the same as "G X 2"
                break;
            case ViewportKey.C:
                Operation!.Free();
                KeepFirstNumber();
                break;
            case ViewportKey.R when Operation is RotateOperation rotate:
                rotate.ToggleTrackball();
                ResetTyping();
                break;
            case ViewportKey.G: SwitchTo(TransformKind.Move); return true;
            case ViewportKey.R: SwitchTo(TransformKind.Rotate); return true;
            case ViewportKey.S: SwitchTo(TransformKind.Scale); return true;
            case ViewportKey.Ctrl: break;
            case ViewportKey.Shift: _fine = true; break;
            case ViewportKey.Tab when shift: ToggleSnapping(); break;
            case ViewportKey.Tab: NextField(); break;
            case ViewportKey.Backspace:
                if (_typed[_typedField].Length > 0) Type(_typed[_typedField][..^1]);
                break;
            case ViewportKey.Minus or ViewportKey.NumpadMinus: // flips the sign, wherever you are in the number
                Type(_typed[_typedField].StartsWith('-') ? _typed[_typedField][1..] : "-" + _typed[_typedField]);
                break;
            case ViewportKey.Period or ViewportKey.NumpadDecimal:
                if (!_typed[_typedField].Contains('.')) Type(_typed[_typedField] + ".");
                break;
            case >= ViewportKey.D0 and <= ViewportKey.D9:
                Type(_typed[_typedField] + (char)('0' + (key - ViewportKey.D0)));
                break;
            case >= ViewportKey.Numpad0 and <= ViewportKey.Numpad9:
                Type(_typed[_typedField] + (char)('0' + (key - ViewportKey.Numpad0)));
                break;
            case ViewportKey.Enter or ViewportKey.Space: Finish(commit: true); return true;
            case ViewportKey.Escape: Finish(commit: false); return true;
            default: return false;
        }
        UpdateOperation();
        Invalidate();
        return true;
    }

    /// <summary>G, R or S during another one: put things back and start that one instead (Blender).</summary>
    private void SwitchTo(TransformKind kind)
    {
        if (_interaction != Interaction.KeyTransform || Operation!.Kind == kind) return;
        bool afterDuplicate = _afterDuplicate;
        Finish(commit: false);
        Begin(kind);
        _afterDuplicate = afterDuplicate;
    }

    private void Type(string text)
    {
        _typed[_typedField] = text;
        SendTyped();
    }

    private void NextField()
    {
        int count = Operation!.FieldCount;
        if (count < 2) return;
        if (_typed.Length != count) Array.Resize(ref _typed, count);
        for (int i = 0; i < count; i++) _typed[i] ??= "";
        _typedField = (_typedField + 1) % count;
    }

    private void SendTyped() =>
        Operation!.SetTyped([.. _typed.Select(t => float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : (float?)null)]);

    private void KeepFirstNumber()
    {
        _typed = [_typed[0]];
        _typedField = 0;
        SendTyped();
    }

    private void ResetTyping()
    {
        _typed = [""];
        _typedField = 0;
        Operation?.SetTyped([]);
    }
}
