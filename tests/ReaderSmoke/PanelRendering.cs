using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal static class PanelRendering
{
    // Exercise the real WPF templates without showing a window or sending desktop input.
    internal static void Verify(string destination)
    {
        Directory.CreateDirectory(destination);
        var dir = Directory.CreateTempSubdirectory("IdlePageRender");
        using var stop = new EventWaitHandle(false, EventResetMode.AutoReset);
        try {
            var reader = new ReaderWindow(new Options(), stop, Path.Combine(dir.FullName,"position"), new NovelLibrary(dir.FullName));
            new WindowInteropHelper(reader).EnsureHandle();
            var panel = new ReaderPanel(reader);
            void Render(string name)
            {
                var root = (FrameworkElement)panel.Content;
                var size = new Size(panel.Width, double.PositiveInfinity);
                root.Measure(size);
                root.Arrange(new Rect(new Size(panel.Width, root.DesiredSize.Height)));
                root.UpdateLayout();
                root.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, () => {});
                var bitmap = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth * 1.25),
                    (int)Math.Ceiling(root.ActualHeight * 1.25),120,120,PixelFormats.Pbgra32);
                bitmap.Render(root);
                var image = new PngBitmapEncoder();
                image.Frames.Add(BitmapFrame.Create(bitmap));
                using var file = File.Create(Path.Combine(destination, name + ".png"));
                image.Save(file);
            }
            void Action(string label) => panel.MenuPane.Children.OfType<Button>().Single(x => Equals(x.Content,label))
                .RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

            Render("menu");
            Action("书架");
            panel.Rows.ItemsSource = Enumerable.Range(1,14).Select(i => new PanelRow($"夜航笔记 · 卷{i}", "", NovelLibrary.Sample,
                Detail:i == 3 ? "第三章 灯塔" : "")).ToList();
            panel.Rows.SelectedIndex = 2;
            Render("shelf");
            var scroller = VisualChildren<ScrollViewer>(panel.Rows).Single();
            var bar = VisualChildren<ScrollBar>(scroller).Single();
            if (scroller.ScrollableHeight <= 0 || bar.Visibility != Visibility.Visible || bar.Style != panel.FindResource("ReaderScrollBar"))
                throw new Exception("Shelf must overflow into the themed scrollbar.");
            scroller.ScrollToBottom();
            panel.Rows.UpdateLayout();
            if (scroller.VerticalOffset <= 0 || bar.Value != scroller.VerticalOffset)
                throw new Exception("Scrollbar must track the visible portion of the book list.");
            panel.Search.Text = "测试";
            Render("search");
            if (panel.Hint.Visibility != Visibility.Collapsed || panel.Notice.Visibility != Visibility.Visible)
                throw new Exception("Typed search and empty state must not overlap the placeholder.");
            Action("当前书目录");
            Render("catalog");
            Action("阅读样式…");
            panel.BrowsePane.Visibility = Visibility.Collapsed;
            Render("style");
            foreach (var slider in panel.Controls.Children.OfType<Slider>()) {
                if (slider.Template.FindName("PART_Track",slider) is not Track { Thumb: not null, IncreaseRepeatButton: not null, DecreaseRepeatButton: not null })
                    throw new Exception("Slider lost its interactive track.");
            }
            panel.Close(); reader.Close();
        } finally { dir.Delete(true); }
        Console.WriteLine("PASS: offscreen menu, bookshelf, catalog, search, scrollbar and style controls.");
    }

    static IEnumerable<T> VisualChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i=0; i < VisualTreeHelper.GetChildrenCount(parent); i++) {
            var child = VisualTreeHelper.GetChild(parent,i);
            if (child is T match) yield return match;
            foreach (var nested in VisualChildren<T>(child)) yield return nested;
        }
    }
}
