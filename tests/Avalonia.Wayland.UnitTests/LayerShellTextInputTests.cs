using System;
using System.Collections.Generic;
using System.Reflection;
using Avalonia.Input.TextInput;
using Avalonia.UnitTests;
using Avalonia.Wayland.Server;
using Avalonia.Wayland.Server.Persistent;
using Moq;
using Xunit;

namespace Avalonia.Wayland.UnitTests;

public class LayerShellTextInputTests : ScopedTestBase
{
    public static bool IsLinux => OperatingSystem.IsLinux();

    [Theory(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    [InlineData(LayerShellKeyboardInteractivity.None)]
    [InlineData(LayerShellKeyboardInteractivity.OnDemand)]
    public void Text_input_feature_is_cached_independently_of_keyboard_policy(
        LayerShellKeyboardInteractivity keyboardInteractivity)
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var worker = new WaylandWorker(new AutomaticRawEventGrouperDispatchQueue());
        using var target = CreateWindow(worker, keyboardInteractivity);

        var feature = Assert.IsAssignableFrom<ITextInputMethodImpl>(
            target.TryGetFeature(typeof(ITextInputMethodImpl)));

        Assert.Same(feature, target.TryGetFeature(typeof(ITextInputMethodImpl)));
        feature.SetClient(Mock.Of<TextInputMethodClient>());
        feature.SetCursorRect(new Rect(10, 20, 1, 16));
        feature.SetOptions(TextInputOptions.Default);
        feature.Reset();
        feature.SetClient(null);
        Assert.Null(target.TextInputSurface);
    }

    [Fact(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    public void Text_input_uses_the_layer_proxy_and_rebinds_to_a_recreated_surface()
    {
        using var app = UnitTestApplication.Start(TestServices.RealFocus);
        var worker = new WaylandWorker(new AutomaticRawEventGrouperDispatchQueue());
        using var target = CreateWindow(worker);
        var feature = Assert.IsAssignableFrom<ITextInputMethodImpl>(
            target.TryGetFeature(typeof(ITextInputMethodImpl)));
        var client = Mock.Of<TextInputMethodClient>();
        feature.SetClient(client);

        var first = AttachSurface(target, worker);
        Assert.Same(first.Surface, target.TextInputSurface!.ProxyTarget);
        Assert.True(first.Surface.HasTextInputClient);
        Assert.NotNull(GetTextInputSink(first.Surface));

        target.Hide();
        var second = AttachSurface(target, worker);
        Assert.True(second.Surface.HasTextInputClient);
        Assert.NotNull(GetTextInputSink(second.Surface));
        Assert.Equal(first.Surface.TextInputSessionToken, second.Surface.TextInputSessionToken);

        feature.SetClient(null);
        Assert.True(second.Surface.HasTextInputClient);
        while (second.Messages.TryDequeue(out var message))
            message();
        Assert.False(second.Surface.HasTextInputClient);
    }

    private static LayerShellWindowImpl CreateWindow(WaylandWorker worker,
        LayerShellKeyboardInteractivity keyboardInteractivity = LayerShellKeyboardInteractivity.OnDemand) =>
        new(worker.Client, new LayerShellOptions
        {
            Width = 100,
            Height = 80,
            KeyboardInteractivity = keyboardInteractivity,
        });

    private static (WLayerSurface Surface, Queue<Action> Messages) AttachSurface(
        LayerShellWindowImpl target, WaylandWorker worker)
    {
        var surface = new WLayerSurface(worker, null!, new LayerShellOptions { Width = 100, Height = 80 });
        var messages = new Queue<Action>();
        var proxy = new WLayerSurfaceProxy(surface, (action, _) => messages.Enqueue(action));
        typeof(LayerShellWindowImpl)
            .GetField("_surfaceProxy", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(target, proxy);

        // Reproduce the sink's registration callback without connecting to a compositor.
        var broker = typeof(LayerShellWindowImpl)
            .GetField("_textInputMethod", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(target)!;
        broker.GetType().GetMethod("OnSurfaceCreated")!.Invoke(broker, null);
        while (messages.TryDequeue(out var message))
            message();

        return (surface, messages);
    }

    private static object? GetTextInputSink(WSurface surface) => typeof(WSurface)
        .GetField("_textInputSink", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(surface);
}
