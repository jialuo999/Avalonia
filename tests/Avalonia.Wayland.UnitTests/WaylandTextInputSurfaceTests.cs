using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia.Wayland.Server;
using Avalonia.Wayland.Server.Persistent;
using Avalonia.Wayland.Server.Transient;
using NWayland.Protocols.Wayland;
using Xunit;

namespace Avalonia.Wayland.UnitTests;

public class WaylandTextInputSurfaceTests
{
    public static bool IsLinux => OperatingSystem.IsLinux();

    [Theory(SkipUnless = nameof(IsLinux), Skip = "Wayland worker requires Linux.")]
    [InlineData(false)]
    [InlineData(true)]
    public void Text_input_focus_resolves_common_surface_tags(bool layer)
    {
        var worker = new WaylandWorker(new AutomaticRawEventGrouperDispatchQueue());
        WSurface surface = layer
            ? new WLayerSurface(worker, null!, new LayerShellOptions { Width = 100, Height = 80 })
            : new WSurface(worker);

        // Only the managed tag dictionary is needed; no native connection is created.
        var wlSurface = (WlSurface)RuntimeHelpers.GetUninitializedObject(typeof(WlSurface));
        GC.SuppressFinalize(wlSurface);
        wlSurface.Tags[typeof(WSurface)] = surface;
        var textInput = new WaylandTextInputV3(null!);
        var seatType = typeof(WaylandTextInputV3).GetNestedType("PerSeat", BindingFlags.NonPublic)!;
        var seat = Activator.CreateInstance(seatType, textInput, 1u)!;
        var listener = seatType.GetMethod("CreateListener")!.Invoke(seat, null)!;
        var focusedSurface = seatType.GetField("FocusedSurface")!;

        InvokeFocusEvent(listener, "Enter", wlSurface);
        Assert.Same(surface, focusedSurface.GetValue(seat));

        InvokeFocusEvent(listener, "Leave", wlSurface);
        Assert.Null(focusedSurface.GetValue(seat));
    }

    private static void InvokeFocusEvent(object listener, string name, WlSurface surface) =>
        listener.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(listener, [null, surface]);
}
