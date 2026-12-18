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
}
