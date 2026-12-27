using Avalonia.Platform;
using Avalonia.Threading;

namespace Avalonia.Wayland;

internal sealed class LayerShellWindowFactory : ILayerShellWindowFactory
{
    public IWindowImpl? TryCreateWindow(LayerShellOptions options)
    {
        Dispatcher.UIThread.VerifyAccess();
        return WaylandLayerShell.IsSupported
            ? WaylandLayerShell.CreateWindowImpl(options)
            : null;
    }
}
