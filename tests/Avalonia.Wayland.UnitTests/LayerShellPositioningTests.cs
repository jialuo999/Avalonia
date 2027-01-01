using System;
using Avalonia.Platform;
using Avalonia.UnitTests;
using Avalonia.Wayland.Server;
using Avalonia.Wayland.Server.Persistent;
using Moq;
using Xunit;

namespace Avalonia.Wayland.UnitTests;

public class LayerShellPositioningTests : ScopedTestBase
{
    public static bool IsLinux => OperatingSystem.IsLinux();

    [Theory(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    [InlineData(1)]
    [InlineData(1.75)]
    [InlineData(2)]
    public void Move_uses_logical_coordinates_and_notifies_after_updating_position(double scale)
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var target = CreateWindow();
        target.RenderScaling = scale;
        var count = 0;
        target.PositionChanged = position =>
        {
            count++;
            Assert.Equal(new PixelPoint(100, 80), position);
            Assert.Equal(position, target.Position);
        };

        target.Move(new PixelPoint(100, 80));
        target.Move(new PixelPoint(100, 80));

        Assert.Equal(new PixelPoint(100, 80), target.Position);
        Assert.Equal(1, count);
        Assert.Equal(new PixelPoint(103, 84), target.PointToScreen(new Point(3, 4)));
        Assert.Equal(new Point(3, 4), target.PointToClient(new PixelPoint(103, 84)));
        target.Dispose();
    }

    [Fact(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    public void Initial_margin_and_consecutive_moves_are_preserved_without_a_surface()
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var target = CreateWindow(margin: new Thickness(20, 30, 0, 0));
        Assert.Equal(new PixelPoint(20, 30), target.Position);

        target.Move(new PixelPoint(target.Position.X + 10, target.Position.Y + 5));
        target.Move(new PixelPoint(target.Position.X + 10, target.Position.Y + 5));

        Assert.Equal(new PixelPoint(40, 40), target.Position);
        target.Dispose();
    }

    [Fact(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    public void Move_invalidates_child_positions_only_when_position_changes()
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var target = CreateWindow();
        var count = 0;
        target.ChildPositionsInvalidated += () => count++;

        target.Move(new PixelPoint(-10, 20));
        target.Move(new PixelPoint(-10, 20));

        Assert.Equal(1, count);
        target.Dispose();
    }

    [Theory(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    [InlineData(LayerShellAnchor.Top | LayerShellAnchor.Left, true)]
    [InlineData(LayerShellAnchor.Top, false)]
    [InlineData(LayerShellAnchor.Left, false)]
    [InlineData(LayerShellAnchor.Top | LayerShellAnchor.Left | LayerShellAnchor.Right, false)]
    [InlineData(LayerShellAnchor.None, false)]
    public void Positioning_feature_is_only_exposed_for_supported_anchors(LayerShellAnchor anchor, bool supported)
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var target = CreateWindow(anchor);
        var feature = target.TryGetFeature(typeof(IWaylandLayerPositioningFeature));

        if (supported)
            Assert.Same(target, feature);
        else
        {
            Assert.Null(feature);
            target.PositionChanged = _ => Assert.Fail("Unsupported anchors must not report a move.");
            target.Move(new PixelPoint(100, 80));
            Assert.Equal(default, target.Position);
        }

        target.Dispose();
    }

    [Fact(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    public void Topmost_is_mapped_to_the_layer_switching_implementation()
    {
        var map = typeof(LayerShellWindowImpl).GetInterfaceMap(typeof(IWindowBaseImpl));
        var index = Array.FindIndex(map.InterfaceMethods, m => m.Name == nameof(IWindowBaseImpl.SetTopmost));

        Assert.True(index >= 0);
        Assert.Equal(typeof(LayerShellWindowImpl), map.TargetMethods[index].DeclaringType);
    }

    [Fact(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    public void Topmost_toggle_changes_layer_without_a_surface()
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var target = CreateWindow();
        var layer = typeof(LayerShellWindowImpl).GetField("_layer",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        Assert.Equal(LayerShellLayer.Overlay, (LayerShellLayer)layer.GetValue(target)!);

        ((IWindowBaseImpl)target).SetTopmost(false);
        Assert.Equal(LayerShellLayer.Bottom, (LayerShellLayer)layer.GetValue(target)!);

        // The mapping is fixed: Topmost=true always targets Top, regardless of
        // the layer the window was created with.
        ((IWindowBaseImpl)target).SetTopmost(true);
        Assert.Equal(LayerShellLayer.Top, (LayerShellLayer)layer.GetValue(target)!);
        Assert.Equal(LayerShellLayer.Top, ((IWaylandLayerPositioningFeature)target).Layer);
        target.Dispose();
    }

    [Fact(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    public void SetLayer_switches_to_any_requested_layer()
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var target = CreateWindow();
        var feature = (IWaylandLayerPositioningFeature)target;

        foreach (var requested in new[]
                 {
                     LayerShellLayer.Background,
                     LayerShellLayer.Bottom,
                     LayerShellLayer.Top,
                     LayerShellLayer.Overlay,
                 })
        {
            feature.SetLayer(requested);
            Assert.Equal(requested, feature.Layer);
        }

        // A no-op request must not disturb the current value.
        feature.SetLayer(LayerShellLayer.Overlay);
        Assert.Equal(LayerShellLayer.Overlay, feature.Layer);
        target.Dispose();
    }

    [Fact(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    public void SetLayer_ignores_requests_after_disposal()
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var target = CreateWindow();
        target.Dispose();

        var feature = (IWaylandLayerPositioningFeature)target;
        feature.SetLayer(LayerShellLayer.Bottom);
        Assert.Equal(LayerShellLayer.Bottom, feature.Layer);
    }

    [Fact(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    public void Unrelated_feature_queries_are_forwarded_to_the_base_implementation()
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var screens = Mock.Of<IScreenImpl>();
        AvaloniaLocator.CurrentMutable.Bind<IScreenImpl>().ToConstant(screens);
        var target = CreateWindow();

        Assert.Same(screens, target.TryGetFeature(typeof(IScreenImpl)));
        Assert.Null(target.TryGetFeature(typeof(IDisposable)));
        target.Dispose();
    }

    [Fact(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    public void Disposed_window_does_not_move_or_notify()
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var target = CreateWindow();
        target.Dispose();
        target.PositionChanged = _ => Assert.Fail("A disposed window must not report a move.");

        target.Move(new PixelPoint(100, 80));

        Assert.Equal(default, target.Position);
    }

    [Fact(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    public void Edge_configure_does_not_shrink_a_positionable_window()
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var target = CreateWindow();
        target.ApplyConfigure(new LayerConfigure(1, 100, 80));
        target.Move(new PixelPoint(1600, 1000));
        target.ApplyConfigure(new LayerConfigure(2, 20, 10));
        Assert.Equal(new Size(100, 80), target.ClientSize);

        target.Resize(new Size(150, 120));
        target.ApplyConfigure(new LayerConfigure(3, 20, 10));
        Assert.Equal(new Size(150, 120), target.ClientSize);
        target.Dispose();
    }

    [Fact(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    public void Non_positionable_layers_still_accept_compositor_size()
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var target = CreateWindow(LayerShellAnchor.Top);
        target.ApplyConfigure(new LayerConfigure(1, 60, 40));
        Assert.Equal(new Size(60, 40), target.ClientSize);
        target.Dispose();
    }

    private static LayerShellWindowImpl CreateWindow(
        LayerShellAnchor anchor = LayerShellAnchor.Top | LayerShellAnchor.Left,
        Thickness margin = default)
    {
        var worker = new WaylandWorker(new AutomaticRawEventGrouperDispatchQueue());
        return new LayerShellWindowImpl(worker.Client, new LayerShellOptions
        {
            Width = 100,
            Height = 80,
            Anchor = anchor,
            Margin = margin,
        });
    }
}
