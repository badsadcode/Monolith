using System.Globalization;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;

namespace Monolith.App.Icons;

/// <summary>One drawable piece of an icon: a shape plus how to paint it.</summary>
public sealed record IconShape(Geometry Geometry, bool Fill, bool Stroke, double StrokeWidth, double[]? Dashes, double Opacity);

/// <summary>
/// Loads Sparky's UI icons (assets/icons/*.svg, embedded as avares://Monolith/Assets/Icons/).
///
/// This is deliberately a tiny SVG reader, not a general one. It understands exactly what the
/// icon pack uses: &lt;g&gt;, &lt;path&gt;, &lt;circle&gt;, &lt;rect rx&gt;, fill/stroke of
/// "currentColor" or "none", stroke-width, stroke-dasharray and opacity, all on a 24×24
/// viewBox with round caps and joins. Colours are never read from the file: "currentColor"
/// becomes the control's Foreground, so icons tint with hover/active/disabled states.
/// If a future icon uses something else, it shows up in the debug output as skipped.
/// </summary>
public static class IconLibrary
{
    public const double ViewBoxSize = 24;

    private static readonly Dictionary<string, IReadOnlyList<IconShape>> Cache = new();

    public static IReadOnlyList<IconShape> Get(string name)
    {
        if (Cache.TryGetValue(name, out var shapes)) return shapes;

        try
        {
            using var stream = AssetLoader.Open(new Uri($"avares://Monolith/Assets/Icons/{name}.svg"));
            var doc = XDocument.Load(stream);
            var list = new List<IconShape>();
            Walk(doc.Root!, Style.Default, list);
            shapes = list;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[icons] '{name}' failed to load: {ex.Message}");
            shapes = [];
        }

        Cache[name] = shapes;
        return shapes;
    }

    /// <summary>Paint settings inherited down the SVG tree, like SVG presentation attributes.</summary>
    private sealed record Style(bool Fill, bool Stroke, double StrokeWidth, double[]? Dashes, double Opacity)
    {
        // SVG defaults: filled black, no stroke.
        public static readonly Style Default = new(true, false, 1, null, 1);

        public Style With(XElement e) => new(
            Fill: Paint(e, "fill") ?? Fill,
            Stroke: Paint(e, "stroke") ?? Stroke,
            StrokeWidth: Number(e, "stroke-width") ?? StrokeWidth,
            Dashes: DashArray(e) ?? Dashes,
            Opacity: Opacity * (Number(e, "opacity") ?? 1));
    }

    private static void Walk(XElement element, Style inherited, List<IconShape> output)
    {
        var style = inherited.With(element);
        Geometry? geometry = element.Name.LocalName switch
        {
            "path" => Geometry.Parse(Attr(element, "d") ?? ""),
            "circle" => new EllipseGeometry(new Rect(
                Num(element, "cx") - Num(element, "r"), Num(element, "cy") - Num(element, "r"),
                Num(element, "r") * 2, Num(element, "r") * 2)),
            "rect" => Rectangle(element),
            _ => null,
        };

        if (geometry is not null)
        {
            output.Add(new IconShape(geometry, style.Fill, style.Stroke, style.StrokeWidth, style.Dashes, style.Opacity));
            return;
        }

        if (element.Name.LocalName is not ("svg" or "g" or "title" or "desc"))
            System.Diagnostics.Debug.WriteLine($"[icons] skipped unsupported <{element.Name.LocalName}>");

        foreach (var child in element.Elements())
            Walk(child, style, output);
    }

    private static Geometry Rectangle(XElement e)
    {
        double rx = Number(e, "rx") ?? Number(e, "ry") ?? 0;
        double ry = Number(e, "ry") ?? rx;
        return new RectangleGeometry(new Rect(Num(e, "x"), Num(e, "y"), Num(e, "width"), Num(e, "height")))
        {
            RadiusX = rx,
            RadiusY = ry,
        };
    }

    private static string? Attr(XElement e, string name) => e.Attribute(name)?.Value;

    private static double Num(XElement e, string name) => Number(e, name) ?? 0;

    private static double? Number(XElement e, string name) =>
        Attr(e, name) is { } s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : null;

    /// <summary>true = paint with Foreground, false = "none", null = inherit.</summary>
    private static bool? Paint(XElement e, string name) => Attr(e, name) switch
    {
        null => null,
        "none" or "transparent" => false,
        _ => true, // "currentColor" (anything else is also treated as Foreground on purpose)
    };

    private static double[]? DashArray(XElement e)
    {
        var s = Attr(e, "stroke-dasharray");
        if (s is null || s == "none") return null;
        return s.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries)
            .Select(x => double.Parse(x, CultureInfo.InvariantCulture))
            .ToArray();
    }
}
