using System;
using System.Collections.Generic;
using System.Reflection;
using Avalonia.UnitTests;
using Avalonia.Wayland.Server;
using Avalonia.Wayland.Server.Persistent;
using Xunit;

namespace Avalonia.Wayland.UnitTests;

public class LayerShellHitTestTests : ScopedTestBase
{
    public static bool IsLinux => OperatingSystem.IsLinux();

    [Theory(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    [InlineData(LayerShellAnchor.None)]
    [InlineData(LayerShellAnchor.Top)]
    [InlineData(LayerShellAnchor.Top | LayerShellAnchor.Left)]
    [InlineData(LayerShellAnchor.Top | LayerShellAnchor.Bottom | LayerShellAnchor.Left | LayerShellAnchor.Right)]
    public void Hit_test_feature_is_available_independently_of_positioning(LayerShellAnchor anchor)
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        using var target = CreateWindow(anchor);

        Assert.Same(target, target.TryGetFeature(typeof(IWaylandSurfaceHitTestFeature)));
    }

    [Fact(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    public void Requested_state_is_cached_without_a_surface_and_survives_hide()
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        using var target = CreateWindow();
        var feature = Assert.IsAssignableFrom<IWaylandSurfaceHitTestFeature>(
            target.TryGetFeature(typeof(IWaylandSurfaceHitTestFeature)));

        Assert.True(GetCachedState(target));

        feature.SetHitTestVisible(false);
        feature.SetHitTestVisible(false);
        target.Hide();
        Assert.False(GetCachedState(target));

        feature.SetHitTestVisible(true);
        Assert.True(GetCachedState(target));
    }

    [Fact(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    public void Requested_state_is_forwarded_to_the_surface_without_inverting_it()
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var worker = new WaylandWorker(new AutomaticRawEventGrouperDispatchQueue());
        using var target = CreateWindow(worker: worker);
        var surface = new WLayerSurface(worker, null!, new LayerShellOptions { Width = 100, Height = 80 });
        var calls = new List<Action>();
        // Capture proxy messages without starting a compositor connection.
        var proxy = new WLayerSurfaceProxy(surface, (action, _) => calls.Add(action));
        typeof(LayerShellWindowImpl)
            .GetField("_surfaceProxy", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(target, proxy);
        var feature = (IWaylandSurfaceHitTestFeature)target;

        feature.SetHitTestVisible(false);
        feature.SetHitTestVisible(false);
        feature.SetHitTestVisible(true);

        Assert.Equal(3, calls.Count);
        Assert.True(GetWorkerCachedState(surface));
        calls[0]();
        Assert.False(GetWorkerCachedState(surface));
        calls[1]();
        Assert.False(GetWorkerCachedState(surface));
        calls[2]();
        Assert.True(GetWorkerCachedState(surface));
        Assert.True(GetCachedState(target));
    }

    private static bool GetCachedState(LayerShellWindowImpl target) => (bool)typeof(LayerShellWindowImpl)
        .GetField("_isHitTestVisible", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(target)!;

    private static bool GetWorkerCachedState(WSurface surface) => (bool)typeof(WSurface)
        .GetField("_hitTestVisible", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(surface)!;

    private static LayerShellWindowImpl CreateWindow(
        LayerShellAnchor anchor = LayerShellAnchor.Top, WaylandWorker? worker = null)
    {
        worker ??= new WaylandWorker(new AutomaticRawEventGrouperDispatchQueue());
        return new LayerShellWindowImpl(worker.Client, new LayerShellOptions
        {
            Width = 100,
            Height = 80,
            Anchor = anchor,
        });
    }
}
