using System.Numerics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Monolith.Core.Geometry;
using Monolith.Rendering;

namespace Monolith.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // The default scene: one 2 m cube resting on the ground (game assets usually
        // have their origin at the base, so it sits on the grid rather than through it).
        var cube = Primitives.Cube(2f);
        Viewport.ShowMesh(cube, Matrix4x4.CreateTranslation(0, 1, 0));
        StatsText.Text =
            $"Verts: {cube.LogicalVertexCount}  |  Edges: 12  |  Faces: {cube.FaceCount}  |  Tris: {cube.TriangleCount}  |  Objects: 1";

        // GL callbacks run on the render thread; hop to the UI thread to touch controls.
        Viewport.RendererReady += info => Dispatcher.UIThread.Post(() => GlInfoText.Text = info);
        Viewport.RendererFailed += ex => Dispatcher.UIThread.Post(() =>
        {
            ViewportErrorText.Text = ex.Message;
            ViewportError.IsVisible = true;
            ViewportHint.IsVisible = false;
        });
    }

    private void GridToggle_Click(object? sender, RoutedEventArgs e) =>
        Viewport.ShowGrid = GridToggle.IsChecked == true;

    // The View menu entry flips the header toggle so both stay in sync.
    private void ToggleGrid_Click(object? sender, RoutedEventArgs e)
    {
        GridToggle.IsChecked = !(GridToggle.IsChecked == true);
        Viewport.ShowGrid = GridToggle.IsChecked == true;
    }

    private void Shading_Click(object? sender, RoutedEventArgs e) =>
        Viewport.Shading = WireframeButton.IsChecked == true ? ShadingMode.Wireframe : ShadingMode.Solid;

    private void Quit_Click(object? sender, RoutedEventArgs e) => Close();
    private void FrameAll_Click(object? sender, RoutedEventArgs e) => Viewport.FrameModel();
    private void ViewFront_Click(object? sender, RoutedEventArgs e) => Viewport.ViewFrom(0f, 0f);
    private void ViewRight_Click(object? sender, RoutedEventArgs e) => Viewport.ViewFrom(MathF.PI / 2f, 0f);
    private void ViewTop_Click(object? sender, RoutedEventArgs e) => Viewport.ViewFrom(0f, 1.55f);

    private async void About_Click(object? sender, RoutedEventArgs e)
    {
        var dialog = new Window
        {
            Title = "About Monolith",
            Width = 380,
            Height = 180,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new(24),
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "Monolith", FontSize = 20, FontWeight = Avalonia.Media.FontWeight.Bold },
                    new TextBlock { Text = "3D asset studio for game makers. Day zero edition." },
                    new TextBlock { Text = "Bad Ideas Works", Classes = { "muted" } },
                },
            },
        };
        await dialog.ShowDialog(this);
    }
}
