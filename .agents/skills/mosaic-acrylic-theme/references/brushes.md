# Acrylic brushes

All names are keys on `MosaicTheme`. Reference them like this:

```xml
Background="{DynamicResource {x:Static mosaic:MosaicTheme.ControlBackgroundBrush}}"
```

with `xmlns:mosaic="http://schemas.apexgate.net/wpf/mosaic-ui"`. In code, use `element.SetResourceReference(property, MosaicTheme.ControlBackgroundBrush)` so the value follows theme changes.

The values below show what Acrylic does. Do not copy them into an app with several themes. Use the keys.

## Surfaces

| Brush | Acrylic value | Use for |
|---|---|---|
| `WindowBackgroundBrush` | The image | Windows only |
| `WindowTitleBarBackgroundBrush` | 12% black | A custom title bar. `WindowTitleBar` uses it already. Only Acrylic defines it. |
| `SurfaceBackgroundBrush` | Transparent | Pages and panels |
| `ControlBackgroundBrush` | 9% white | Cards |
| `ControlBackgroundLightBrush` | 10% white | Raised areas |
| `ControlTextBackgroundBrush` | 35% black | Text inputs, lists, editors |
| `PopupBackgroundBrush`, `PopupControlBackgroundBrush`, `PopupTextBackgroundBrush` | An opaque, darker image | Popups that would otherwise use the window, control or text brush |
| `ListViewItemAlternateBackgroundBrush` | 6% white | Alternate rows |

## Text and lines

| Brush | Acrylic value | Use for |
|---|---|---|
| `WindowForegroundBrush`, `ControlForegroundBrush`, `ControlTextForegroundBrush` | White | Text |
| `ControlTextSecondaryForegroundBrush` | 75% white | Descriptions |
| `PlaceholderTextBrush` | 65% white | Hints, line numbers |
| `ControlDisabledForegroundBrush` | 45% white | Disabled text |
| `ControlBorderBrush` | 16% white | Borders |
| `ControlSeparatorBrush` | 12% white | Separators |

## States and accents

| Brush | Acrylic value | Use for |
|---|---|---|
| `ControlHoverBackgroundBrush` | 13% white | Hover |
| `ControlHoverBorderBrush` | 35% white | Hover border |
| `AccentBrush`, `SelectionBackgroundBrush` | The image's hue, dark | Fills **under white text** |
| `ControlSelectedBorderBrush` | The image's hue, bright | Focus borders, active icons, or a fill under **dark** text |
| `HyperLinkBrush` | The image's hue, bright | Links |

Do not put white text on `ControlSelectedBorderBrush`, or use `AccentBrush` for thin lines and icons. In Acrylic the first is too bright and the second too dark.

## The Launcher's fixed palette

The Launcher only has Acrylic, so it defines fixed tints for custom controls such as its tiles. Use these **only in an app whose one theme is Acrylic**, and only where no theme brush fits.

```xml
<SolidColorBrush x:Key="TileBackground" Color="#12FFFFFF" />
<SolidColorBrush x:Key="TileBorder" Color="#14FFFFFF" />
<SolidColorBrush x:Key="ButtonBackground" Color="#1AFFFFFF" />
<SolidColorBrush x:Key="ButtonBorder" Color="#24FFFFFF" />
<SolidColorBrush x:Key="BarBackground" Color="#47000000" />
<SolidColorBrush x:Key="InsetBackground" Color="#4D000000" />
<SolidColorBrush x:Key="InputFocusBorder" Color="#70FFFFFF" />
<SolidColorBrush x:Key="PanelBorder" Color="#33FFFFFF" />
<SolidColorBrush x:Key="PrimaryText" Color="White" />
<SolidColorBrush x:Key="SecondaryText" Color="#CCFFFFFF" />
<SolidColorBrush x:Key="TertiaryText" Color="#A6FFFFFF" />
<SolidColorBrush x:Key="TextOnAccent" Color="#FF101014" />
```

- `BarBackground` is for a command bar along the window's bottom edge, and `InsetBackground` for text boxes and editors.
- Its primary button fills with `ControlSelectedBorderBrush` and uses `TextOnAccent` for its text.
- Its buttons and text boxes have a corner radius of 8, and its window 12.
- Its fonts are `Segoe UI Variable Text, Segoe UI` at 13, with `Segoe UI Variable Display` for headings.
