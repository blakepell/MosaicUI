# MarkdownViewer

A lookless, WPF-native Markdown viewer that renders Markdown text into a FlowDocument hosted in a read-only RichTextBox so formatted content can be selected and copied as rich text. Markdown can be supplied directly or loaded from a WPF resource/local file with `Source`; relative Markdown links navigate in place and `GoBack()` returns to the previous document.

```xml
<mosaic:MarkdownViewer Source="/MyApp;component/Docs/index.md" />
```

Files loaded from an application pack URI must use the WPF `Resource` build action.

## Live preview

By default, changing `Markdown` updates the preview immediately. For typing or streaming text, set
`RenderDelay` to a positive `TimeSpan` to group changes. This example uses 75 milliseconds.

```xml
<mosaic:MarkdownViewer Markdown="{Binding PreviewMarkdown}"
                       RenderDelay="0:0:0.075" />
```

The first edit starts the timer. Later edits replace the pending text without restarting the timer,
so the preview can keep updating during continuous input. The property itself always holds the latest
text. Setting the delay back to zero flushes a pending update. Loading a `Source` or applying a new
template also renders immediately.

Each viewer reuses frozen local and Base64 images across edits, up to 16 images and an estimated
16 MiB. Local files are checked by resolved URI, modification time and size. Keep the timestamp
current when replacing files of the same size. Network and pack URIs use WPF's usual loading behavior.

## Zoom

Hold `Ctrl` and turn the mouse wheel to zoom the document from 8 through 32 pixels. Each
wheel notch changes the base size by one pixel and scales headings proportionally.

![MarkdownViewer](./images/MarkdownViewer.png)

