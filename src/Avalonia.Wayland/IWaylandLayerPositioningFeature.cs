namespace Avalonia.Wayland;

/// <summary>
/// Identifies a layer window that supports application positioning through
/// <see cref="Avalonia.Platform.IWindowImpl.Move"/>.
/// </summary>
/// <remarks>
/// Query the window implementation's TryGetFeature method. Positions are requested
/// offsets in output-local logical pixels.
/// Only surfaces anchored to the top and left edges expose this feature.
/// </remarks>
public interface IWaylandLayerPositioningFeature
{
    /// <summary>
    /// Gets the layer the surface currently targets.
    /// </summary>
    LayerShellLayer Layer { get; }

    /// <summary>
    /// Switches the surface to the requested layer. Changing the layer tears
    /// down the current surface and recreates it in the new layer, since
    /// <c>zwlr_layer_surface_v1</c> has no set_layer request. Position, size,
    /// hit-test visibility and cursor state are preserved.
    /// </summary>
    void SetLayer(LayerShellLayer layer);
}
