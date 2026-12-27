using Avalonia.Platform;

namespace Avalonia.Wayland;

/// <summary>
/// Creates a window implementation backed by a <c>zwlr_layer_shell_v1</c> surface.
/// Registered by <see cref="WaylandPlatform"/> during Wayland initialization.
/// </summary>
public interface ILayerShellWindowFactory
{
    /// <summary>
    /// Creates a layer surface window on the UI thread, or returns <c>null</c>
    /// when the compositor does not advertise <c>zwlr_layer_shell_v1</c>.
    /// </summary>
    IWindowImpl? TryCreateWindow(LayerShellOptions options);
}
