using System;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Dialogs;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Input.TextInput;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Platform.Storage.FileIO;
using Avalonia.Platform.Surfaces;
using Avalonia.Wayland.Server;
using Avalonia.Wayland.Server.Persistent;

namespace Avalonia.Wayland;

/// <summary>
/// Window implementation backed by <c>zwlr_layer_surface_v1</c> instead of an
/// xdg toplevel. Used for shell surfaces that must not appear in the taskbar
/// and are passive by default. Keyboard focus is controlled by the layer-shell
/// options. They have no decorations or compositor-driven move/resize gestures.
/// </summary>
internal sealed class LayerShellWindowImpl : WindowBaseImpl, IWindowImpl,
    IWaylandLayerPositioningFeature, IWaylandSurfaceHitTestFeature
{
    private readonly LayerShellOptions _options;
    private LayerShellLayer _layer;
    private LayerSurfaceCreateResult? _handle;
    private WLayerSurfaceProxy? _surfaceProxy;
    private WaylandTextInputMethod? _textInputMethod;
    private FallbackStorageProvider? _storageProvider;
    private WindowState _windowState = WindowState.Normal;
    private string? _title;
    private string? _appId;
    private int _resizeDepth;
    private Size _requestedSize;
    private Thickness _margin;
    private bool _isHitTestVisible = true;

    private bool CanPosition => _options.Anchor == (LayerShellAnchor.Top | LayerShellAnchor.Left);

    public LayerShellWindowImpl(WaylandWorkerClient client, LayerShellOptions options)
        : base(client)
    {
        _options = options;
        _layer = options.Layer;
        _margin = options.Margin;
        _requestedSize = new Size(
            Math.Max(1, options.Width),
            Math.Max(1, options.Height));
    }

    public override IPlatformRenderSurface[] Surfaces => _handle?.GetRenderSurfaces() ?? [];

    public override PixelPoint Position => CanPosition
        ? new PixelPoint((int)Math.Round(_margin.Left), (int)Math.Round(_margin.Top))
        : default;

    internal override WXdgShellSurfaceProxy? SurfaceProxy => null;

    internal override WSurfaceProxy? PopupParentProxy => _surfaceProxy;

    internal override WSurfaceProxy? SurfaceProxyForCursor => _surfaceProxy;

    public override IPopupImpl? CreatePopup() => new PopupImpl(Client, this);

    public override Size? FrameSize => null;

    public override Size MaxAutoSizeHint => new(800, 600);

    public override void Show(bool activate, bool isDialog)
    {
        if (IsDisposed)
            throw new ObjectDisposedException(nameof(LayerShellWindowImpl));

        if (CurrentSink is null)
            CurrentSink = new Sink(this);

        Client.AnyThreadWakeupRenderLoop();
    }

    /// <summary>
    /// Maps <c>Topmost</c> onto a fixed layer pair: <see cref="LayerShellLayer.Top"/>
    /// when enabled, <see cref="LayerShellLayer.Bottom"/> when disabled. The
    /// mapping is deterministic and does not depend on creation options; callers
    /// that need another layer use <see cref="SetLayer"/> directly.
    /// </summary>
    void IWindowBaseImpl.SetTopmost(bool value)
        => SetLayer(value ? LayerShellLayer.Top : LayerShellLayer.Bottom);

    /// <inheritdoc />
    public LayerShellLayer Layer => _layer;

    /// <summary>
    /// Switches the surface to the requested layer.
    /// <c>zwlr_layer_surface_v1</c> has no set_layer request, so a change
    /// tears down the sink and lets <see cref="Show"/> create it again with
    /// the new layer. Margin, size, hit-test visibility and cursor state
    /// live on this impl and survive the rebuild.
    /// </summary>
    public void SetLayer(LayerShellLayer layer)
    {
        if (layer == _layer)
            return;
        _layer = layer;
        if (IsDisposed || CurrentSink is null)
            return;
        Hide();
        Show(false, false);
    }

    internal void ApplyConfigure(LayerConfigure configure)
    {
        var size = CanPosition ? _requestedSize : new Size(
            Math.Max(1, configure.Width),
            Math.Max(1, configure.Height));

        if (size == ClientSize)
            return;

        ClientSize = size;
        Resized?.Invoke(size, WindowResizeReason.Layout);
    }

    // ---- xdg-only concepts: no-op on a layer surface --------------------

    public WindowState WindowState
    {
        get => _windowState;
        set { }
    }

    public bool WindowStateGetterIsUsable => false;

    public Action<WindowState>? WindowStateChanged { get; set; }

    public void SetTitle(string? title) => _title = title;

    public void SetAppId(string? appId) => _appId = appId;

    public void SetParent(IWindowImpl? parent) { }

    public void SetEnabled(bool enable) => IsEnabled = enable;

    public void SetHitTestVisible(bool isHitTestVisible)
    {
        _isHitTestVisible = isHitTestVisible;
        _surfaceProxy?.SetHitTestVisible(isHitTestVisible);
    }

    public Action? GotInputWhenDisabled { get; set; }

    public void SetWindowDecorations(WindowDecorations enabled) { }

    public void SetIcon(IWindowIconImpl? icon) { }

    public void ShowTaskbarIcon(bool value) { }

    public void CanResize(bool value) { }

    public void SetCanMinimize(bool value) { }

    public void SetCanMaximize(bool value) { }

    public Func<WindowCloseReason, bool>? Closing { get; set; }

    public bool IsClientAreaExtendedToDecorations => false;

    public Action<bool>? ExtendClientAreaToDecorationsChanged { get; set; }

    public bool NeedsManagedDecorations => false;

    public PlatformRequestedDrawnDecoration RequestedDrawnDecorations =>
        PlatformRequestedDrawnDecoration.None;

    public Action? DrawnDecorationsRequestChanged { get; set; }

    public Thickness ExtendedMargins => default;

    public Thickness OffScreenMargin => default;

    public void BeginMoveDrag(PointerPressedEventArgs e) { }

    public void BeginResizeDrag(WindowEdge edge, PointerPressedEventArgs e) { }

    public void Move(PixelPoint point)
    {
        if (!CanPosition || IsDisposed || Position == point)
            return;

        //positioning uses logical pixels
        _margin = new Thickness(point.X, point.Y, _margin.Right, _margin.Bottom);
        _surfaceProxy?.SetMargin(
            point.Y, (int)Math.Round(_margin.Right), (int)Math.Round(_margin.Bottom), point.X);
        PositionChanged?.Invoke(point);
        InvalidateChildPositions();
    }

    public void SetMinMaxSize(Size minSize, Size maxSize) { }

    public void SetExtendClientAreaToDecorationsHint(bool extendIntoClientAreaHint) { }

    public void SetExtendClientAreaTitleBarHeightHint(double titleBarHeight) { }

    void IWindowImpl.SetShadowExtents(Thickness extents) { }

    // ---- sizing ---------------------------------------------------------

    public void Resize(Size clientSize, WindowResizeReason reason = WindowResizeReason.Application)
    {
        if (_resizeDepth > 5)
            return;

        var width = Math.Max(1, clientSize.Width);
        var height = Math.Max(1, clientSize.Height);
        var target = new Size(width, height);

        if (Math.Abs(target.Width - ClientSize.Width) < 0.01 &&
            Math.Abs(target.Height - ClientSize.Height) < 0.01)
            return;

        try
        {
            _resizeDepth++;
            _requestedSize = target;

            // Post the new size before waking the render loop so the commit
            // that attaches the next buffer carries the new surface size.
            _surfaceProxy?.SetSize(
                (uint)Math.Max(1, Math.Round(width, MidpointRounding.AwayFromZero)),
                (uint)Math.Max(1, Math.Round(height, MidpointRounding.AwayFromZero)));

            ClientSize = target;
            Resized?.Invoke(target, reason);
        }
        finally
        {
            _resizeDepth--;
        }
    }

    public override object? TryGetFeature(Type featureType)
    {
        if (featureType == typeof(IWaylandSurfaceHitTestFeature))
            return this;

        if (featureType == typeof(IWaylandLayerPositioningFeature))
            return CanPosition ? this : null;

        if (featureType == typeof(ITextInputMethodImpl))
            return _textInputMethod ??= new WaylandTextInputMethod(this);

        if (featureType == typeof(IStorageProvider))
            return _storageProvider ??= new FallbackStorageProvider(BuildStorageFactories());

        return base.TryGetFeature(featureType);
    }

    private Func<System.Threading.Tasks.Task<IStorageProvider?>>[] BuildStorageFactories() =>
    [
        // A layer surface has no xdg_toplevel to export via xdg-foreign, so
        // there is no valid parent_window handle for the portal dialog.
        // Use the managed in-process picker instead of an unparented portal
        // window.
        () => System.Threading.Tasks.Task.FromResult<IStorageProvider?>(
            ((PresentationSource?)InputRoot)?.FocusRoot is TopLevel topLevel
                ? new ManagedStorageProvider(topLevel)
                : null),
    ];

    private new sealed class Sink : WindowBaseImpl.Sink, IWLayerSurfaceEventSink
    {
        private new LayerShellWindowImpl Parent => (LayerShellWindowImpl)base.Parent;
        private LayerSurfaceCreateResult? _handle;
        private WLayerSurfaceProxy? _surfaceProxy;
        private LayerConfigure? _initialConfigure;

        public Sink(LayerShellWindowImpl parent) : base(parent)
        {
            _handle = Parent.Client.CreateLayerSurfaceHandle(
                new WLayerSurfaceEventSinkProxy(this, WaylandMarshallers.UIThread),
                Parent._options with
                {
                    Layer = Parent._layer,
                    Width = Parent._requestedSize.Width,
                    Height = Parent._requestedSize.Height,
                    Margin = Parent._margin,
                });

            _surfaceProxy = _handle.Proxy;
            Parent._handle = _handle;
            Parent._surfaceProxy = _surfaceProxy;

            if (!Parent._isHitTestVisible)
                _surfaceProxy.SetHitTestVisible(false);

            var initial = _handle.BasicInitCompleted.GetAwaiter().GetResult();
            _initialConfigure = initial;
            Parent.ApplyConfigure(initial);
            _surfaceProxy.SetPendingAckSerial(initial.Serial);

            if (Parent.CurrentCursor is not null)
                Parent.ApplyCurrentCursor(_surfaceProxy);

            // Restore text-input registration and client state after hide/show.
            Parent._textInputMethod?.OnSurfaceCreated();
        }

        protected override void DisconnectFromSurface()
        {
            var proxy = Parent._surfaceProxy;
            Parent._handle = null;
            Parent._surfaceProxy = null;
            proxy?.Disconnect();
        }

        public void OnConfigure(LayerConfigure configure)
        {
            if (IsDisposed)
                return;

            // The constructor already applied the initial configure
            // synchronously; skip its marshalled duplicate.
            if (ReferenceEquals(configure, _initialConfigure))
            {
                _initialConfigure = null;
                return;
            }

            Parent.ApplyConfigure(configure);
            _surfaceProxy?.SetPendingAckSerial(configure.Serial);
        }

        public void OnClosed()
        {
            if (IsDisposed)
                return;

            if (Parent.Closing?.Invoke(WindowCloseReason.WindowClosing) != true)
                Dispose();
        }

        protected override void OnInputWhileDisabled() => Parent.GotInputWhenDisabled?.Invoke();
    }
}
