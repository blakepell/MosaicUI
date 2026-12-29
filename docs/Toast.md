# Toast / ToastManager

`ToastManager` displays transient `ToastMessage` notification cards over a host element using the WPF adorner layer. Toasts can auto-dismiss after a duration or stay open until closed, support success/info/warning/error severities, and can be positioned in any corner, centered along the top or bottom edge, or in the center of the host surface.

## Basic usage

Create a manager for the element that should host the toast overlay:

```csharp
private ToastManager? _toastManager;

private void OnLoaded(object sender, RoutedEventArgs e)
{
    _toastManager ??= new ToastManager(this);
}
```

Show a timed toast:

```csharp
_toastManager.Show(
    "Saved",
    "Your changes were saved.",
    ToastSeverity.Success,
    TimeSpan.FromSeconds(4),
    ToastQuadrant.BottomRight);
```

Show a persistent toast with a close button by passing `null` for the duration:

```csharp
var toast = _toastManager.Show(
    "Connection lost",
    "Reconnect when the network is available.",
    ToastSeverity.Warning,
    null,
    ToastQuadrant.TopRight);

toast.Dismissed += (_, e) =>
{
    // e.Reason is Timeout, ClosedByUser, Programmatic, or ActionInvoked.
};
```

Add a button that dismisses the toast and runs an action:

```csharp
_toastManager.Show(
    "Item removed",
    "",
    ToastSeverity.Success,
    TimeSpan.FromSeconds(7),
    ToastQuadrant.TopRight,
    "Undo",
    () => RestoreItem());
```

For an application-wide instance, initialize the default manager once over a root element:

```csharp
ToastManager.Initialize(MainGrid);
ToastManager.Default?.Show("Ready", "Notifications are enabled.");
```

Show a toast on the desktop, above the system tray of the primary monitor, with `ToastQuadrant.SystemTray`:

```csharp
_toastManager.Show(
    "Download complete",
    "Your file is ready.",
    ToastSeverity.Success,
    TimeSpan.FromSeconds(6),
    ToastQuadrant.SystemTray);
```

This is the only position displayed outside of the host element. The toast appears in its own topmost window, so it is visible when the application is minimized or behind other windows. It does not take focus, and an open toast does not keep the application running. Managers on the same UI thread share one system tray stack.

## Key members

| Member | Description |
|---|---|
| `ToastManager.Initialize(UIElement adornedElement)` | Creates `ToastManager.Default` over a host element. |
| `ToastManager.Show(...)` | Creates and displays a `ToastMessage`. Returns the toast so callers can listen for dismissal or dismiss it manually. |
| `ToastManager.DismissAll()` | Dismisses every open toast managed by the instance. |
| `ToastManager.ActiveCount` | Number of currently displayed toasts. |
| `ToastManager.ToastShown` | Raised when a toast is shown. |
| `ToastManager.AllDismissed` | Raised after the last open toast has been dismissed. |
| `ToastMessage.Dismiss(...)` | Dismisses a toast programmatically. |
| `ToastMessage.Dismissed` | Raised once when the toast finishes dismissing. |

## Options

| Type | Values |
|---|---|
| `ToastSeverity` | `Success`, `Info`, `Warning`, `Error` |
| `ToastQuadrant` | `TopLeft`, `TopMiddle`, `TopRight`, `Center`, `BottomLeft`, `BottomMiddle`, `BottomRight`, `SystemTray` |
| `ToastDismissReason` | `Timeout`, `ClosedByUser`, `Programmatic`, `ActionInvoked` |

Except for `SystemTray`, the host element must be loaded and beneath an `AdornerDecorator`; normal WPF window content satisfies this by default.
