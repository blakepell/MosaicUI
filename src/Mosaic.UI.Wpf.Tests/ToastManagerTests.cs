/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Mosaic.UI.Wpf.Common;
using Mosaic.UI.Wpf.Controls;
using Xunit;

namespace Mosaic.UI.Wpf.Tests
{
    public class ToastManagerTests
    {
        /// <summary>
        /// Runs the test body on an STA thread, which WPF controls require.
        /// </summary>
        private static void RunSta(Action action)
        {
            Exception? failure = null;

            var thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            });

            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (failure != null)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        /// <summary>
        /// Drains the dispatcher queue so layout, rendering and the adorner layer catch up.
        /// </summary>
        private static void Pump()
        {
            for (int i = 0; i < 3; i++)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.SystemIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            }
        }

        /// <summary>
        /// Shows an off screen window whose content is a grid, which is the surface toasts and
        /// dialogs are hosted over, and runs the test body against it.
        /// </summary>
        private static void WithWindow(Action<Window, Grid> body)
        {
            RunSta(() =>
            {
                var window = new Window
                {
                    Width = 800,
                    Height = 600,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    Left = -4000,
                    Top = -4000
                };

                var grid = new Grid();
                window.Content = grid;
                window.Show();
                Pump();

                try
                {
                    body(window, grid);
                }
                finally
                {
                    window.Close();
                }
            });
        }

        /// <summary>
        /// Enumerates a visual and everything beneath it.
        /// </summary>
        private static IEnumerable<DependencyObject> SelfAndDescendants(DependencyObject root)
        {
            yield return root;

            int count = VisualTreeHelper.GetChildrenCount(root);

            for (int i = 0; i < count; i++)
            {
                foreach (var descendant in SelfAndDescendants(VisualTreeHelper.GetChild(root, i)))
                {
                    yield return descendant;
                }
            }
        }

        [Fact]
        public void FindHost_ResolvesTheWindowContent()
        {
            WithWindow((window, grid) =>
            {
                var child = new Button();
                grid.Children.Add(child);
                Pump();

                Assert.Same(grid, ToastManager.FindHost(child));
            });
        }

        [Fact]
        public void FindHost_ResolvesTheWindowContentForElementsInsideAnAdorner()
        {
            WithWindow((window, grid) =>
            {
                var content = new Button();
                var dialog = new ModalDialog { Content = content };
                _ = dialog.ShowAsync(grid);
                Pump();

                // Window.GetWindow cannot see out of an adorner because adorners do not inherit the
                // window service property; FindHost walks the visual tree instead.
                Assert.Null(Window.GetWindow(content));
                Assert.Same(grid, ToastManager.FindHost(content));

                dialog.Close();
            });
        }

        [Fact]
        public void ForElement_SharesOneManagerPerSurface()
        {
            WithWindow((window, grid) =>
            {
                var first = new Button();
                var second = new Button();
                grid.Children.Add(first);
                grid.Children.Add(second);
                Pump();

                var manager = ToastManager.ForElement(first);

                Assert.NotNull(manager);
                Assert.Same(grid, manager!.AdornedElement);
                Assert.Same(manager, ToastManager.ForElement(second));
            });
        }

        [Theory]
        [InlineData(ToastQuadrant.TopLeft, 0, 0, true)]
        [InlineData(ToastQuadrant.TopMiddle, 1, 0, true)]
        [InlineData(ToastQuadrant.TopRight, 2, 0, true)]
        [InlineData(ToastQuadrant.Center, 1, 1, true)]
        [InlineData(ToastQuadrant.BottomLeft, 0, 2, false)]
        [InlineData(ToastQuadrant.BottomMiddle, 1, 2, false)]
        [InlineData(ToastQuadrant.BottomRight, 2, 2, false)]
        public void Show_PlacesTheStackAtTheRequestedPosition(ToastQuadrant quadrant, int column, int row, bool newestFirst)
        {
            WithWindow((window, grid) =>
            {
                var manager = new ToastManager(grid);
                var first = manager.Show("First", "Message", ToastSeverity.Info, null, quadrant);
                var second = manager.Show("Second", "Message", ToastSeverity.Info, null, quadrant);
                Pump();

                var panel = Assert.IsType<StackPanel>(first.Parent);
                Assert.Same(panel, second.Parent);
                Assert.Same(newestFirst ? second : first, panel.Children[0]);

                // The leading, centered and trailing offsets for a stack with a 16 pixel margin.
                var origin = panel.TranslatePoint(new Point(0, 0), grid);
                double[] x = [16, (grid.ActualWidth - panel.ActualWidth) / 2, grid.ActualWidth - panel.ActualWidth - 16];
                double[] y = [16, (grid.ActualHeight - panel.ActualHeight) / 2, grid.ActualHeight - panel.ActualHeight - 16];

                // Layout rounding can move the stack by up to a pixel.
                Assert.InRange(origin.X, x[column] - 1, x[column] + 1);
                Assert.InRange(origin.Y, y[row] - 1, y[row] + 1);
            });
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out Win32.RECT rect);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(IntPtr hWnd, int index);

        /// <summary>
        /// Pumps the dispatcher until the condition is met or five seconds have passed.
        /// </summary>
        private static void PumpUntil(Func<bool> condition)
        {
            var timeout = System.Diagnostics.Stopwatch.StartNew();

            while (!condition() && timeout.Elapsed < TimeSpan.FromSeconds(5))
            {
                Pump();
                Thread.Sleep(10);
            }

            Assert.True(condition());
        }

        [Fact]
        public void Show_SystemTray_UsesATopmostWindowAboveTheTray()
        {
            WithWindow((window, grid) =>
            {
                // Not in a visual tree: the system tray does not need an adorner layer.
                var manager = new ToastManager(new Grid());
                var toast = manager.Show("Tray", "Message", ToastSeverity.Info, null, ToastQuadrant.SystemTray);
                Pump();

                var source = Assert.IsType<HwndSource>(PresentationSource.FromVisual(toast));
                Assert.NotSame(PresentationSource.FromVisual(grid), source);

                const int GWL_EXSTYLE = -20;
                const int WS_EX_TOPMOST = 0x8;
                Assert.NotEqual(0, GetWindowLong(source.Handle, GWL_EXSTYLE) & WS_EX_TOPMOST);

                var workArea = ToastTrayHost.GetPrimaryWorkArea();
                Assert.True(GetWindowRect(source.Handle, out var rect));
                Assert.Equal(workArea.Right, rect.Right);
                Assert.Equal(workArea.Bottom, rect.Bottom);

                // The stack sits in the lower right corner, inside of the 16 pixel margin.  The stack is
                // measured because the toast itself is offset while its entrance animation runs.
                var root = (FrameworkElement)source.RootVisual;
                var panel = Assert.IsType<StackPanel>(toast.Parent);
                var corner = panel.TranslatePoint(new Point(panel.ActualWidth, panel.ActualHeight), root);
                Assert.InRange(corner.X, root.ActualWidth - 17, root.ActualWidth - 15);
                Assert.InRange(corner.Y, root.ActualHeight - 17, root.ActualHeight - 15);

                toast.Dismiss();
                PumpUntil(() => source.IsDisposed);
                Assert.Equal(0, manager.ActiveCount);
            });
        }

        [Fact]
        public void DismissAll_SystemTray_LeavesToastsFromOtherManagers()
        {
            WithWindow((window, grid) =>
            {
                var first = new ToastManager(grid);
                var second = new ToastManager(grid);
                var firstToast = first.Show("First", "Message", ToastSeverity.Info, null, ToastQuadrant.SystemTray);
                var secondToast = second.Show("Second", "Message", ToastSeverity.Info, null, ToastQuadrant.SystemTray);
                Pump();

                var source = (HwndSource)PresentationSource.FromVisual(secondToast);
                Assert.Same(PresentationSource.FromVisual(firstToast), source);

                first.DismissAll();
                PumpUntil(() => first.ActiveCount == 0);

                Assert.Equal(1, second.ActiveCount);
                Assert.False(source.IsDisposed);

                second.DismissAll();
                PumpUntil(() => source.IsDisposed);
            });
        }

        [Fact]
        public void Show_PlacesTheToastAboveAnOpenModalDialog()
        {
            WithWindow((window, grid) =>
            {
                var box = new CopyTextBox { ShowToast = true, Text = "copied" };
                var dialog = new ModalDialog { Content = box };
                _ = dialog.ShowAsync(grid);
                Pump();

                box.Copy();
                Pump();

                var adorners = AdornerLayer.GetAdornerLayer(grid)!.GetAdorners(grid);

                Assert.NotNull(adorners);
                Assert.Equal(2, adorners!.Length);

                // Adorners render in the order they were added, so the toast host must be last.
                Assert.Single(SelfAndDescendants(adorners[0]).OfType<ModalDialog>());
                Assert.Single(SelfAndDescendants(adorners[1]).OfType<ToastMessage>());

                dialog.Close();
            });
        }

        [Fact]
        public void Show_WithAnActionDismissesTheToastAndRunsTheActionOnce()
        {
            WithWindow((window, grid) =>
            {
                int runs = 0;
                var toast = new ToastManager(grid).Show("Removed", "", ToastSeverity.Success, null, ToastQuadrant.TopRight, "Undo", () => runs++);
                ToastDismissReason? reason = null;
                toast.Dismissed += (_, e) => reason = e.Reason;
                Pump();

                var button = SelfAndDescendants(toast).OfType<Button>().Single(x => Equals(x.Content, "Undo"));
                Assert.True(button.IsVisible);

                button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

                var timeout = DateTime.UtcNow.AddSeconds(5);
                while (reason == null && DateTime.UtcNow < timeout)
                {
                    Pump();
                }

                Assert.Equal(1, runs);
                Assert.Equal(ToastDismissReason.ActionInvoked, reason);
            });
        }

        [Fact]
        public void Show_MovesTheToastHostBackToTheTopWhenAnotherAdornerWasAddedAfterIt()
        {
            WithWindow((window, grid) =>
            {
                var manager = new ToastManager(grid);
                manager.Show("First", "Shown before the dialog opened.", ToastSeverity.Info, null);
                Pump();

                var dialog = new ModalDialog { Content = new Button() };
                _ = dialog.ShowAsync(grid);
                Pump();

                var layer = AdornerLayer.GetAdornerLayer(grid)!;

                // The dialog was added last and therefore currently covers the toast host.
                Assert.Single(SelfAndDescendants(layer.GetAdorners(grid)![1]).OfType<ModalDialog>());

                manager.Show("Second", "Shown while the dialog is open.", ToastSeverity.Info, null);
                Pump();

                var adorners = layer.GetAdorners(grid);

                Assert.Equal(2, adorners!.Length);
                Assert.Equal(2, SelfAndDescendants(adorners[1]).OfType<ToastMessage>().Count());
                Assert.Empty(SelfAndDescendants(adorners[1]).OfType<ModalDialog>());

                dialog.Close();
            });
        }
    }
}
