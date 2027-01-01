/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using System.Windows.Media.Imaging;

namespace Mosaic.UI.Wpf.Controls
{
    /// <summary>
    /// Viewer-local, dispatcher-confined LRU for frozen bitmaps. A small list avoids
    /// hashing large data URIs and keeps the most recently used image first.
    /// </summary>
    internal sealed class MarkdownImageCache
    {
        private const int MaxEntries = 16;
        private const long MaxBytes = 16 * 1024 * 1024;
        private readonly List<Entry> _entries = new();
        private long _bytes;

        private sealed record Entry(string Key, BitmapImage Image, long Bytes, DateTime? Modified, long? Length);

        internal BitmapImage? Get(string key, FileInfo? file = null)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (entry.Key != key)
                {
                    continue;
                }

                if (file != null && (!file.Exists || entry.Modified != file.LastWriteTimeUtc || entry.Length != file.Length))
                {
                    Remove(i);
                    return null;
                }

                if (i > 0)
                {
                    _entries.RemoveAt(i);
                    _entries.Insert(0, entry);
                }

                return entry.Image;
            }

            return null;
        }

        internal void Add(string key, BitmapImage image, FileInfo? file = null)
        {
            // Count decoded pixels, the UTF-16 key and any retained base64 source bytes.
            long bytes = (long)image.PixelWidth * image.PixelHeight * Math.Max(4, (image.Format.BitsPerPixel + 7) / 8)
                         + key.Length * (file == null ? 3L : 2L);
            if (bytes > MaxBytes || file is { Exists: false })
            {
                return;
            }

            while (_entries.Count >= MaxEntries || _bytes + bytes > MaxBytes)
            {
                Remove(_entries.Count - 1);
            }

            _entries.Insert(0, new Entry(key, image, bytes, file?.LastWriteTimeUtc, file?.Length));
            _bytes += bytes;
        }

        private void Remove(int index)
        {
            _bytes -= _entries[index].Bytes;
            _entries.RemoveAt(index);
        }
    }
}
