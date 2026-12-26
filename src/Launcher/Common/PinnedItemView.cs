/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using System.Windows.Data;

namespace Launcher.Common;

/// <summary>
/// Shows only pinned tiles while keeping search and editing on the complete collection.
/// </summary>
public sealed class PinnedItemView : ListCollectionView
{
    public PinnedItemView(ObservableCollection<LaunchItem> items) : base(items)
    {
        this.Source = items;
        this.Filter = static item => item is LaunchItem { Pinned: true };
    }

    public ObservableCollection<LaunchItem> Source { get; }

    /// <summary>
    /// Maps a visible tile or the gap after the last tile to the saved collection.
    /// </summary>
    public int SourceIndex(int index) => index == this.Count
        ? this.Source.Count
        : this.Source.IndexOf((LaunchItem)this.GetItemAt(index));
}
