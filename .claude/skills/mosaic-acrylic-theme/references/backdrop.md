# Acrylic backdrop

These `ThemeManager` members only affect Acrylic. `ThemeManager` does not save them, so keep the choices in the app's settings and apply them at startup.

| Member | Purpose |
|---|---|
| `AcrylicSource` | `DesktopWallpaper` (default) or `SystemAccent`, a gradient from the Windows accent color |
| `AcrylicImage` | An image that replaces the source. `null` returns to the source. |
| `RefreshAcrylic()` | Reads the wallpaper or accent color again. Does nothing in other themes. |

For a fixed image, add it to the project as a `Resource` and set it in `App.xaml`:

```xml
<mosaic:ThemeManager
    AcrylicImage="/Assets/backdrop.jpg"
    Native="True"
    SystemColors="True"
    Theme="Acrylic" />
```

Images with large areas of color work best. The theme darkens bright images itself.

## Darkness overlay

The Launcher covers the image with 15% black. Make the overlay the **first** child of the window's root grid so it is behind everything, and let it span every row and column:

```xml
<Border
    x:Name="AcrylicShade"
    Grid.RowSpan="99"
    Grid.ColumnSpan="99"
    Background="Black"
    IsHitTestVisible="False"
    Opacity="0" />
```

In an app with only Acrylic, set `Opacity="0.15"` and stop there. With several themes, show it only in Acrylic:

```csharp
public MainWindow()
{
    this.InitializeComponent();

    ThemeManager.ThemeChanged += this.ThemeManager_OnThemeChanged;
    this.Closed += (_, _) => ThemeManager.ThemeChanged -= this.ThemeManager_OnThemeChanged;
    this.UpdateShade(AppServices.GetRequiredService<ThemeManager>().Theme);
}

private void ThemeManager_OnThemeChanged(object? sender, MosaicThemeMode theme) => this.UpdateShade(theme);

private void UpdateShade(MosaicThemeMode theme) =>
    AcrylicShade.Opacity = theme == MosaicThemeMode.Acrylic ? 0.15 : 0;
```

If the darkness is a user setting, limit it to 0 through 0.8.

## An image the user chooses

Load it small and freeze it. A frozen image is processed only once.

```csharp
/// <summary>
/// Loads a backdrop image, or returns <see langword="null"/> when the file cannot be read.
/// </summary>
private static ImageSource? LoadBackdrop(string path)
{
    try
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad; // Does not keep the file locked.
        image.DecodePixelWidth = 480;                 // It is blurred, so this is enough.
        image.UriSource = new Uri(path);
        image.EndInit();
        image.Freeze();
        return image;
    }
    catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException
                                   or UriFormatException or COMException or ArgumentException)
    {
        Trace.TraceWarning("The backdrop image {0} could not be read: {1}", path, ex.Message);
        return null;
    }
}
```

Assign the result to `AcrylicImage`. `null` falls back to `AcrylicSource`, so the app still looks right. Tell the user the image could not be opened.

## Following wallpaper changes

The wallpaper is read when the theme is applied. That is enough for most apps. An app that runs for days, such as a tray app, can follow changes. Windows announces one change several times and before the new file is complete, so this waits for it to settle and refreshes only when something changed.

```csharp
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Microsoft.Win32;
using Mosaic.UI.Wpf.Themes;

/// <summary>
/// Refreshes the Acrylic theme when the desktop wallpaper or accent color changes. Create it on the UI thread.
/// </summary>
public sealed class AcrylicWallpaperWatcher : IDisposable
{
    private readonly ThemeManager _themes;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private (string Path, DateTime Written) _wallpaper = GetWallpaper();

    public AcrylicWallpaperWatcher(ThemeManager themes)
    {
        _themes = themes;
        _timer.Tick += (_, _) => this.Refresh();
        SystemEvents.UserPreferenceChanged += this.OnUserPreferenceChanged;
    }

    public void Dispose()
    {
        // The event is static, so it would keep this object alive.
        SystemEvents.UserPreferenceChanged -= this.OnUserPreferenceChanged;
        _timer.Stop();
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.Desktop or UserPreferenceCategory.General or UserPreferenceCategory.Color)
        {
            _timer.Dispatcher.BeginInvoke(() =>
            {
                _timer.Stop();
                _timer.Start();
            });
        }
    }

    private void Refresh()
    {
        _timer.Stop();
        var wallpaper = GetWallpaper();

        if (wallpaper != _wallpaper || _themes.AcrylicSource == AcrylicBackdropSource.SystemAccent)
        {
            _wallpaper = wallpaper;
            _themes.RefreshAcrylic();
        }
    }

    private static (string Path, DateTime Written) GetWallpaper()
    {
        const uint getDesktopWallpaper = 0x0073;
        var buffer = new char[1024];

        if (!SystemParametersInfo(getDesktopWallpaper, (uint)buffer.Length, buffer, 0))
        {
            return ("", default);
        }

        var path = new string(buffer).TrimEnd('\0');
        return (path, File.Exists(path) ? File.GetLastWriteTimeUtc(path) : default);
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint action, uint size, [Out] char[] value, uint flags);
}
```

Create it after startup and dispose it on exit.

## Borderless transparent windows

`WindowChromeBehavior` gives a normal window rounded corners, and it turns `AllowsTransparency` off. Only a window that needs its own shape or shadow should use `AllowsTransparency="True"`, and then without `WindowChromeBehavior`. Such a window, like the Launcher's, paints the image on borders:

```xml
<Grid Margin="24">
    <Border Background="#FF18181C" CornerRadius="12">
        <Border.Effect>
            <DropShadowEffect BlurRadius="24" Direction="270" Opacity=".55" ShadowDepth="4" />
        </Border.Effect>
    </Border>
    <Border Background="{DynamicResource {x:Static mosaic:MosaicTheme.WindowBackgroundBrush}}" CornerRadius="12" />
    <!--  The darkness overlay, also with CornerRadius="12", and then the content  -->
</Grid>
```

The shadow is on a separate border so that the content is not redrawn through the effect. In an app with several themes, replace `#FF18181C` with `WindowBackgroundBrush`.
