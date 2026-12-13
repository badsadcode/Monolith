using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Monolith.App.Icons;

/// <summary>
/// Draws one of Sparky's icons, tinted with the inherited Foreground.
/// XAML: <c>&lt;ic:Icon Kind="tool-move" /&gt;</c> (Kind = file name without .svg).
/// Default size is 18×18; set Width/Height to change it.
/// </summary>
public sealed class Icon : Control
{
    public static readonly StyledProperty<string?> KindProperty =
        AvaloniaProperty.Register<Icon, string?>(nameof(Kind));

    /// <summary>Inherits like text colour does, so icons follow button/menu states.</summary>
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<Icon>();

    static Icon()
    {
        AffectsRender<Icon>(KindProperty, ForegroundProperty);
        AffectsMeasure<Icon>(KindProperty);
    }

    public string? Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(18, 18);

    public override void Render(DrawingContext context)
    {
        if (string.IsNullOrEmpty(Kind) || Foreground is not { } brush) return;

        var shapes = IconLibrary.Get(Kind);
        double size = Math.Min(Bounds.Width, Bounds.Height);
        if (size <= 0 || shapes.Count == 0) return;

        double scale = size / IconLibrary.ViewBoxSize;
        var offset = new Vector((Bounds.Width - size) / 2, (Bounds.Height - size) / 2);

        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offset)))
        {
            foreach (var shape in shapes)
            {
                using var _ = context.PushOpacity(shape.Opacity);
                var pen = shape.Stroke
                    ? new Pen(brush, shape.StrokeWidth, Dashes(shape), PenLineCap.Round, PenLineJoin.Round)
                    : null;
                context.DrawGeometry(shape.Fill ? brush : null, pen, shape.Geometry);
            }
        }
    }

    // SVG dash lengths are in user units; Avalonia's are multiples of the stroke width.
    private static DashStyle? Dashes(IconShape shape) =>
        shape.Dashes is { Length: > 0 } d ? new DashStyle(d.Select(x => x / shape.StrokeWidth), 0) : null;
}
