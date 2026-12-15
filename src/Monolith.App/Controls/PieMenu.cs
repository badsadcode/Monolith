using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Monolith.App.Icons;

namespace Monolith.App.Controls;

/// <summary>One choice in a pie menu. A null action shows it greyed out.</summary>
public sealed record PieItem(string Text, Action? Run, string? Icon = null, bool Current = false);

/// <summary>
/// A pie menu as in Blender: choices around the mouse, picked by direction. Either tap the key and
/// click (or press 1–8), or hold the key, flick towards a choice and let go.
/// It lies over the viewport and only exists for the mouse and keyboard while it's open.
/// </summary>
public sealed class PieMenu : Canvas
{
    private const double Radius = 92;
    private const double DeadZone = 14; // closer than this to the middle picks nothing

    // Blender's order of filling a pie: left, right, bottom, top, then the corners.
    private static readonly Vector[] Directions =
        [new(-1, 0), new(1, 0), new(0, 1), new(0, -1), new(-1, -1), new(1, -1), new(-1, 1), new(1, 1)];

    private readonly List<(PieItem Item, Border Box, Vector Direction)> _choices = [];
    private Point _centre;
    private int _hot = -1;

    public PieMenu()
    {
        IsVisible = false;
        Focusable = true;
        Background = Brushes.Transparent; // so the whole area takes the mouse
    }

    /// <summary>It closed, with or without a choice.</summary>
    public event Action? Closed;

    /// <summary>Open around <paramref name="at"/>. Items fill left, right, bottom, top, then the corners; null leaves a gap.</summary>
    public void Show(Point at, Size area, string title, IReadOnlyList<PieItem?> items)
    {
        Children.Clear();
        _choices.Clear();
        _hot = -1;
        // Keep the whole pie in view when the mouse is near an edge.
        double marginX = Math.Min(260, area.Width / 2), marginY = Math.Min(120, area.Height / 2);
        _centre = new Point(Math.Clamp(at.X, marginX, area.Width - marginX), Math.Clamp(at.Y, marginY, area.Height - marginY));

        Place(new Border
        {
            Width = 2 * DeadZone, Height = 2 * DeadZone, CornerRadius = new(DeadZone),
            BorderThickness = new(3), BorderBrush = Brush("AccentBrush"),
        }, _centre, default);
        Place(new TextBlock { Text = title, Classes = { "muted" }, FontSize = 12 }, _centre + new Vector(0, DeadZone + 12), default);

        for (int i = 0; i < items.Count && i < Directions.Length; i++)
        {
            if (items[i] is not { } item) continue;
            var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
            if (item.Icon is not null) row.Children.Add(new Icon { Kind = item.Icon, Width = 16, Height = 16 });
            row.Children.Add(new TextBlock { Text = item.Text });
            var box = new Border
            {
                Child = row,
                Padding = new(12, 7),
                CornerRadius = new(8),
                BorderThickness = new(1),
                BorderBrush = Brush(item.Current ? "AccentLightBrush" : "LineBrush"),
                Background = Brush("PanelRaisedBrush"),
                Opacity = item.Run is null ? 0.45 : 1,
            };
            var d = Directions[i];
            bool corner = d.X != 0 && d.Y != 0;
            Place(box, _centre + new Vector(d.X * Radius * (corner ? 0.8 : 1), d.Y * Radius * (corner ? 0.55 : 1)), d);
            _choices.Add((item, box, d / d.Length));
        }
        IsVisible = true;
        Focus();
    }

    /// <summary>Put a control so it grows away from the middle: towards the left on the left side, and so on.</summary>
    private void Place(Control control, Point at, Vector direction)
    {
        Children.Add(control);
        control.Measure(Size.Infinity);
        var size = control.DesiredSize;
        SetLeft(control, at.X - size.Width * (1 - Math.Sign(direction.X)) / 2);
        SetTop(control, at.Y - size.Height / 2);
    }

    private static IBrush? Brush(string key) =>
        Application.Current!.TryGetResource(key, null, out var brush) ? brush as IBrush : null;

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Highlight(e.GetPosition(this) - _centre);
        e.Handled = true;
    }

    private void Highlight(Vector fromCentre)
    {
        int hot = -1;
        if (fromCentre.Length > DeadZone)
        {
            double best = 0.6; // about 50° either side
            for (int i = 0; i < _choices.Count; i++)
            {
                double match = Vector.Dot(fromCentre / fromCentre.Length, _choices[i].Direction);
                if (match > best) { best = match; hot = i; }
            }
        }
        if (hot == _hot) return;
        _hot = hot;
        for (int i = 0; i < _choices.Count; i++)
            _choices[i].Box.Background = Brush(i == hot && _choices[i].Item.Run is not null ? "AccentBrush" : "PanelRaisedBrush");
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        e.Handled = true;
        Highlight(e.GetPosition(this) - _centre);
        Close(e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ? _hot : -1);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        e.Handled = true;
        if (e.Key == Key.Escape) Close(-1);
        else if (e.Key == Key.Enter) Close(_hot);
        else if (e.Key is >= Key.D1 and <= Key.D8 && e.Key - Key.D1 < _choices.Count) Close(e.Key - Key.D1);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        e.Handled = true;
        bool modifier = e.Key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt;
        if (!modifier && _hot >= 0) Close(_hot); // held, flicked, let go
    }

    private void Close(int choice)
    {
        if (!IsVisible) return;
        IsVisible = false;
        Closed?.Invoke(); // first, so whatever runs finds the viewport focused
        if (choice >= 0) _choices[choice].Item.Run?.Invoke();
    }
}
