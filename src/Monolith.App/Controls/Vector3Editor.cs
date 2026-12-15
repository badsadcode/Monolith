using System.Globalization;
using System.Numerics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;

namespace Monolith.App.Controls;

/// <summary>
/// Three number fields (X, Y, Z) with a unit, for the properties panel.
/// A value is committed when you press Enter or leave the field; Esc puts the old value back.
/// Accepts "1.5" and "1,5" (decimal comma locales), with or without the unit typed.
/// Numbers are shown with a dot, like Blender, whatever the system locale.
/// </summary>
public sealed class Vector3Editor : Grid
{
    private readonly TextBox[] _boxes = new TextBox[3];
    private Vector3 _value;
    private bool _updating;

    /// <summary>Raised with the new value when the user commits an edit.</summary>
    public event Action<Vector3>? ValueCommitted;

    /// <summary>Shown after each number, e.g. "m" or "°".</summary>
    public string Unit { get; set; } = "";

    /// <summary>.NET number format for display.</summary>
    public string Format { get; set; } = "0.###";

    public Vector3Editor()
    {
        ColumnDefinitions = new ColumnDefinitions("*,*,*");

        string[] axisNames = ["X", "Y", "Z"];
        for (int i = 0; i < 3; i++)
        {
            var box = new TextBox { Classes = { "value" }, Margin = new(2), Tag = i };
            ToolTip.SetTip(box, axisNames[i]);
            int axis = i;
            box.KeyDown += (_, e) =>
            {
                if (e.Key is Key.Enter or Key.Return) { Commit(axis); e.Handled = true; }
                else if (e.Key == Key.Escape) { Show(); e.Handled = true; }
            };
            box.LostFocus += (_, _) => Commit(axis);
            SetColumn(box, i);
            Children.Add(box);
            _boxes[i] = box;
        }
        HorizontalAlignment = HorizontalAlignment.Stretch;
    }

    public Vector3 Value
    {
        get => _value;
        set { _value = value; Show(); }
    }

    private void Show()
    {
        _updating = true;
        for (int i = 0; i < 3; i++)
            _boxes[i].Text = _value[i].ToString(Format, CultureInfo.InvariantCulture) + (Unit.Length > 0 ? " " + Unit : "");
        _updating = false;
    }

    private void Commit(int axis)
    {
        if (_updating || !IsEnabled) return;
        var text = (_boxes[axis].Text ?? "");
        if (Unit.Length > 0) text = text.Replace(Unit, "");
        text = text.Replace(',', '.').Trim();
        if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) || !float.IsFinite(number))
        {
            Show(); // not a number: quietly restore
            return;
        }
        if (MathF.Abs(number - _value[axis]) < 1e-6f)
        {
            Show(); // normalise formatting, no change
            return;
        }
        var v = _value;
        v[axis] = number;
        _value = v;
        Show();
        ValueCommitted?.Invoke(v);
    }
}
