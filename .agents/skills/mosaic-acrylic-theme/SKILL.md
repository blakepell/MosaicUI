---
name: mosaic-acrylic-theme
description: "Add the Mosaic UI Acrylic theme (dark, translucent controls over a blurred image) to a WPF app. Use when: adding Acrylic as a selectable theme, making Acrylic the default or only theme, giving an app the Mosaic Launcher look, adding Acrylic to a theme toggle button on the title bar, theme menu or settings page, or fixing an Acrylic window with opaque panels, see-through popups, a repeated backdrop, light native controls or a wrongly colored SyntaxEditor, AvalonEdit or AvalonDock."
argument-hint: "Path to the WPF project, plus 'add' (one of several themes, the default), 'default' (also the starting theme) or 'only' (no other theme)"
---

# Mosaic Acrylic Theme

Acrylic is a **dark** theme. Each window paints a blurred, darkened image, and the controls on it are translucent tints. The image comes from the desktop wallpaper unless the app chooses another, and the accent color comes from the image. It is not a live blur of what is behind the window, so windows do not need `AllowsTransparency`.

In other themes, windows, panels and popups can share one opaque brush. In Acrylic they cannot, and most of the work is fixing that.

Read these when a step points to them:

- `references/brushes.md`: which brush goes where, and the Launcher's fixed palette
- `references/backdrop.md`: choosing the image, the darkness overlay, and following wallpaper changes

## 1. Look at the app

**Version.** Acrylic needs `MosaicUIWpf` **2026.12.25.1** or later. Update `MosaicUIWpf.AvalonDock` to the same version if the app uses it. For a project reference, check that `MosaicThemeMode.Acrylic` exists.

**Mosaic setup.** `App.xaml` needs a `ThemeManager`. If there is none, set up Mosaic first (the `mosaic-setup-project` skill does this, if available).

**Mode.** Use what the user asked for. Otherwise use `add`.

| Mode | Result | Colors allowed in the app's XAML |
|---|---|---|
| `add` | Acrylic joins the existing themes. The current default stays. | Theme brushes only. Fixed white tints would break the light themes. |
| `default` | As `add`, and new users start in Acrylic. | Theme brushes only. |
| `only` | Acrylic is the only theme, like the Launcher. Theme switching is removed. | Theme brushes, or the fixed palette in `references/brushes.md`. |

**Search the app** (skip `bin` and `obj`), and use the results as the work list:

| Search for | Fix in |
|---|---|
| `ToggleTheme`, `CycleTheme`, `MosaicThemeMode`, `ThemeChanged` | Steps 3 and 4 |
| `WindowBackgroundBrush`, `WindowBackgroundColor`, `ControlBackgroundColor` | Step 5 |
| `Background="#`, `Background="White"`, `Fill="#`, `Foreground="Black"`, `Brushes.`, `Color.FromRgb` | Step 5 |
| `StaticResource {x:Static` with a `MosaicTheme` or `SystemColors` key | Step 5 |
| `<Popup`, `ContextMenu`, `ToolTip`, `AllowsTransparency` | Step 5 |
| `<Style TargetType=` without `BasedOn` | Step 6 |
| `SyntaxEditor`, `ScriptEditorControl`, `TextEditor`, `DockingManager`, `WebView2`, `WindowsFormsHost` | Step 7 |

## 2. ThemeManager

```xml
<ResourceDictionary.MergedDictionaries>
    <mosaic:ThemeManager
        Native="True"
        SystemColors="True"
        Theme="Dark" />
    <!--  The app's own dictionaries go after ThemeManager  -->
</ResourceDictionary.MergedDictionaries>
```

- `Native="True"` styles the built-in WPF controls. Without it they stay light.
- `SystemColors="True"` makes anything painted with `SystemColors` brushes translucent too.
- Put `ThemeManager` directly in the application's `MergedDictionaries`. `SyntaxEditor` does not find one that is nested in another dictionary, and starts in Light.
- For `default` and `only`, set `Theme="Acrylic"` **and** do step 3. The saved setting replaces this value at startup.
- `UseRoundedButtons` has no effect in Acrylic, which has its own rounded buttons. Leave it as it is for the other themes.
- If the app turned `Native` off because another library (such as Actipro) styles the native controls, leave it off, select that library's dark theme while Acrylic is active, and tell the user that those controls will not be translucent.

## 3. Saved theme

`MosaicApp` copies `IAppSettings.Theme` to `ThemeManager.Theme` at startup, so the setting wins over `App.xaml`.

**`add`:** the default does not change. Check that the setting can hold Acrylic. A setter, validator or converter that only accepts certain themes will silently drop it.

**`default`:** also change the initial value in `AppSettings`. Users who already have a settings file keep their saved theme.

```csharp
[ObservableProperty]
private MosaicThemeMode _theme = MosaicThemeMode.Acrylic;
```

**`only`:** make the setting constant, so that an old settings file cannot bring another theme back:

```csharp
[JsonIgnore]
public MosaicThemeMode Theme
{
    get => MosaicThemeMode.Acrylic;
    set { } // Required by IAppSettings.
}
```

An app that does not use `MosaicApp` has to save and restore the theme itself.

## 4. Theme button and theme pickers

Update **every** place that changes or shows the theme, not only the title bar.

**`ToggleTheme()` never selects Acrylic.** It switches between Light and Dark, and goes from Acrylic to Light. Replace it with one of these:

- `CycleTheme()`, if the app should offer every theme: Light, Dark, Black, Blackest, Acrylic, Blue, High Contrast.
- The app's own list, if it offers only some. Keep its themes and order, and add Acrylic after the last dark one:

```csharp
private static readonly MosaicThemeMode[] ThemeCycle =
[
    MosaicThemeMode.Light,
    MosaicThemeMode.Dark,
    MosaicThemeMode.Acrylic
];

private void ButtonToggleTheme_OnClick(object sender, RoutedEventArgs e)
{
    var themes = AppServices.GetRequiredService<ThemeManager>();
    var next = ThemeCycle[(Array.IndexOf(ThemeCycle, themes.Theme) + 1) % ThemeCycle.Length];

    themes.Theme = next;
    AppServices.GetRequiredService<AppSettings>().Theme = next;
}
```

If the app cycles with a `switch`, add an arm that leads to Acrylic and one that leaves it. A `_ =>` arm that was only reached from the last theme may otherwise skip the new one.

If the title bar has no theme button and the app has several themes, add one:

```xml
<mosaic:WindowTitleBar>
    <mosaic:WindowTitleBar.RightContent>
        <Button
            AutomationProperties.Name="Change theme"
            Click="ButtonToggleTheme_OnClick"
            Content="&#xE793;"
            FontFamily="Segoe MDL2 Assets"
            Style="{DynamicResource {x:Static mosaic:MosaicTheme.WindowTitleBarButtonStyle}}"
            ToolTip="Change theme (Light, Dark, Acrylic)" />
    </mosaic:WindowTitleBar.RightContent>
</mosaic:WindowTitleBar>
```

Also update:

- Tooltips that list the themes.
- Theme menus: add an item, its click handler, and its line in the code that updates the check marks.
- Theme combo boxes on settings pages, unless they are filled from the enum.
- Code that decides whether the theme is dark. `theme == MosaicThemeMode.Dark` leaves Acrylic with light-theme colors and icons. Use `theme != MosaicThemeMode.Light`, which is the rule Mosaic uses.

For `only`, remove the button, menu items, handlers and settings instead.

## 5. Windows, panels and popups

Every window, dialogs included, paints the image itself:

```xml
<Window
    mosaic:WindowChromeBehavior.CaptionHeight="0"
    mosaic:WindowChromeBehavior.IsEnabled="True"
    mosaic:WindowChromeBehavior.ResizeBorderThickness="5"
    Background="{DynamicResource {x:Static mosaic:MosaicTheme.WindowBackgroundBrush}}"
    Foreground="{DynamicResource {x:Static mosaic:MosaicTheme.WindowForegroundBrush}}">
```

`WindowTitleBar` tints itself. Remove any background placed behind it. A window with the standard Windows title bar works, but that bar does not match, so prefer `WindowChromeBehavior` with `WindowTitleBar`.

Inside the window, choose brushes by role:

| Role | `MosaicTheme` brush |
|---|---|
| Page, panel, menu bar or root grid | `SurfaceBackgroundBrush`, or no background |
| Card or raised area | `ControlBackgroundBrush` or `ControlBackgroundLightBrush` |
| Text input, list or editor | `ControlTextBackgroundBrush` |
| Popup or floating panel | `PopupBackgroundBrush`, `PopupControlBackgroundBrush` or `PopupTextBackgroundBrush` |

Rules:

1. **Use `WindowBackgroundBrush` only on a window** or on the outermost border of a transparent window. On a panel it paints a second copy of the image. This is the most common fix.
2. **Popups need a `Popup...` brush.** With the others, the content underneath shows through. This includes `Popup` content, custom `ToolTip` and `ContextMenu` templates, and panels that slide over other content.
3. **Use `DynamicResource`** for theme and `SystemColors` keys. `StaticResource` keeps the colors of the theme that was active at load.
4. **Do not build brushes from `WindowBackgroundColor` or `ControlBackgroundColor`.** They stay opaque in Acrylic. Use the matching brush.
5. **Do not nest cards.** The tints add up and turn gray. Leave the inner one without a background.
6. Replace fixed colors with theme brushes. Keep colors that carry meaning, such as a chart series or a color swatch, but check that they are readable on a dark background.

The `Surface...` and `Popup...` brushes look the same as the regular ones in every other theme, so these changes are safe there.

## 6. Native controls

With `Native="True"`, the built-in controls need no per-control settings. What breaks them is the app's own XAML:

- An implicit style without `BasedOn` replaces the Mosaic style, and the control goes back to its light Windows look. Add it:

  ```xml
  <Style BasedOn="{StaticResource {x:Type Button}}" TargetType="Button">
  ```

- That style must not be written directly in `App.xaml`'s own `ResourceDictionary`. There, `BasedOn` finds nothing and reports no error, and the control stays light. Move it to its own file, merged after `ThemeManager`. Styles in a window's or control's resources work.

- `Background`, `Foreground` or `BorderBrush` set on a control overrides the theme. Remove it unless it is there for a reason.
- Custom `ControlTemplate`s need theme brushes for their hover, pressed, selected and disabled states too.
- `DataGrid` and `ListView` row, header and cell styles need the same check. For alternating rows use `ListViewItemAlternateBackgroundBrush`.

## 7. Editors and hosted content

**`mosaic:SyntaxEditor`** needs no colors. It follows the theme and uses the dark highlighting in Acrylic. Set `Language`, keep `FollowGlobalTheme="True"` (the default), and remove code that sets `Theme` by hand.

- It sets its own background, foreground, line number, selection and border colors when it loads and at each theme change, so values set in XAML are lost. Remove them.
- Do not put it on a `ControlTextBackgroundBrush` panel. The editor already has that tint, and two make it nearly black.
- Its selection stays blue and does not follow the image's accent color. This is expected.

**`mosaic:ScriptEditorControl`** contains a `SyntaxEditor` and works the same way, but its own `Background` and `BorderBrush` can be set.

**AvalonEdit's `TextEditor`** does not follow the theme. Its built-in highlighting is made for white backgrounds and is hard to read here. Replace it with `mosaic:SyntaxEditor`, which derives from it. If it has to stay, set its colors:

```xml
<avalonEdit:TextEditor
    x:Name="Editor"
    Background="{DynamicResource {x:Static mosaic:MosaicTheme.ControlTextBackgroundBrush}}"
    Foreground="{DynamicResource {x:Static mosaic:MosaicTheme.ControlTextForegroundBrush}}"
    LineNumbersForeground="{DynamicResource {x:Static mosaic:MosaicTheme.PlaceholderTextBrush}}" />
```

```csharp
// After InitializeComponent(). TextArea is ICSharpCode.AvalonEdit.Editing.TextArea and TextView is ICSharpCode.AvalonEdit.Rendering.TextView.
Editor.TextArea.SetResourceReference(TextArea.SelectionBrushProperty, MosaicTheme.SelectionBackgroundBrush);
Editor.TextArea.SetResourceReference(TextArea.SelectionForegroundProperty, MosaicTheme.SelectionForegroundBrush);
Editor.TextArea.TextView.SetResourceReference(TextView.LinkTextForegroundBrushProperty, MosaicTheme.HyperLinkBrush);
```

It also needs a dark highlighting definition. Completion windows need `PopupTextBackgroundBrush`.

**Mosaic AvalonDock** follows the theme. Keep an existing `ThemeChanged` handler that assigns a new AvalonDock `MosaicTheme` to `DockingManager.Theme`. Each docked view's root needs `SurfaceBackgroundBrush` or no background.

**`VT52Terminal`** is black on purpose. Leave it.

**`WebView2` and `WindowsFormsHost`** cannot be translucent. Give them an opaque dark background near `#18181C`, and a dark page or theme.

**Unsubscribing.** `ThemeManager.ThemeChanged` is static, so a view that subscribes and never unsubscribes is never released. The event also fires when the image changes while the theme stays Acrylic.

## 8. Backdrop (optional)

The default is the desktop wallpaper with no extra settings. The Launcher also covers the image with 15% black, which makes text easier to read. For that look, or for an accent color gradient, a custom image or wallpaper tracking, follow `references/backdrop.md`. In `add` mode, do not add backdrop settings unless the user asks.

## 9. Check the result

1. Build with no errors.
2. Repeat the searches from step 1. Every remaining match should be deliberate.
3. Run the app if you can, and take screenshots. Build errors do not reveal a wrong brush. In Acrylic, look at:
   - Each window and dialog: one continuous image, with no repeated copies or opaque blocks.
   - An open combo box, menu, tooltip, and the app's own popups: nothing shows through.
   - Text boxes, lists, grids and buttons, including hover, selected and disabled.
   - Editors: a dark background, readable highlighting, and visible selected text.
4. Use the theme button to go all the way around. It should reach Acrylic and leave it. Check a light theme too, since the brush changes affect every theme.
5. Restart in Acrylic, and check that the theme was restored.

Tell the user what you changed, which theme places now include Acrylic, what stays opaque and why, and anything you could not check by running the app.

## Problems

| Problem | Cause |
|---|---|
| The theme button skips Acrylic | It calls `ToggleTheme()`, or its own list lacks Acrylic (step 4). |
| `App.xaml` says Acrylic, but another theme appears | The saved setting replaced it (step 3). |
| The image does not show | An opaque element covers the window (step 5). |
| The image repeats in a panel | The panel uses `WindowBackgroundBrush` (step 5, rule 1). |
| Text shows through a popup | It uses a translucent brush (step 5, rule 2). |
| One kind of native control is light | An implicit style without `BasedOn`, or one written directly in `App.xaml` (step 6). All of them: `Native` is off. |
| The editor stays white | `FollowGlobalTheme` is off, `ThemeManager` is nested (step 2), or it is a plain `TextEditor` (step 7). |
| Selections or accents keep the previous theme's blue after switching to Acrylic while running | A library bug in 2026.12.25.1, fixed in later versions. Update the package instead of working around it. A `SyntaxEditor` selection is always blue (step 7). |
| The backdrop is a plain gradient | The wallpaper or image could not be read. The reason is in the trace output. |
| The backdrop shows an old wallpaper | Call `RefreshAcrylic()`, or follow wallpaper changes (`references/backdrop.md`). |
