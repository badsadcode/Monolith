using Avalonia.Markup.Xaml;

namespace Monolith.App.Icons;

/// <summary>
/// <c>Icon="{ic:IconFor act-save}"</c>: creates a fresh 16 px <see cref="Icon"/> for slots such
/// as MenuItem.Icon, where each item needs its own control instance.
/// </summary>
public sealed class IconForExtension(string kind) : MarkupExtension
{
    public string Kind { get; set; } = kind;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Icon { Kind = Kind, Width = 16, Height = 16 };
}
