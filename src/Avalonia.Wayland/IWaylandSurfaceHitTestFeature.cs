namespace Avalonia.Wayland;

/// <summary>
/// Controls whether a Wayland surface participates in compositor input hit testing.
/// </summary>
/// <remarks>
/// Query the window implementation's TryGetFeature method and use this feature on the UI thread.
/// This affects the whole surface, not individual controls or separately hosted popup surfaces.
/// The requested state is preserved while the window is hidden.
/// </remarks>
public interface IWaylandSurfaceHitTestFeature
{
    /// <summary>
    /// Sets whether the surface receives pointer and touch input. Passing <c>false</c>
    /// lets input pass through to surfaces underneath without affecting rendering.
    /// This does not change keyboard focus or interactivity.
    /// </summary>
    void SetHitTestVisible(bool isHitTestVisible);
}
