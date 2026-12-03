using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

class Smoke
{
    [DllImport("user32")] static extern nint SendMessage(nint hwnd, uint msg, nint wp, nint lp);
    static void Check(bool pass, string what) { if (!pass) throw new Exception(what); }

    static void Click(ReaderPanel panel, string label)
    {
        var button = LogicalTreeHelper.GetChildren(panel).OfType<DependencyObject>()
            .SelectMany(Descendants).OfType<Button>().First(b => (string)b.Content == label && b.IsVisible);
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }
    static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        yield return node;
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            foreach (var nested in Descendants(child)) yield return nested;
    }
    static void Choose(ReaderPanel p, PanelRow row)
    {
        p.Rows.SelectedItem = row;
        p.Rows.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
            HwndSource.FromHwnd(p.Handle), 0, System.Windows.Input.Key.Enter)
            { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent });
    }

    [STAThread] static void Main(string[] args)
    {
        if (args is ["--locate", var handleText])
        {
            var hwnd = (nint)long.Parse(handleText);
            var frame = Task.Run(() => new ComposerLocator().Locate(hwnd)).GetAwaiter().GetResult();
            Check(frame.HasValue, "visible Codex composer");
            Console.WriteLine(frame.Value);
            return;
        }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        if (args is ["--render-panels", var destination]) {
            PanelRendering.Verify(destination);
            return;
        }
        if (args is ["--cache-check"]) {
            var cache = new NovelLibrary(NovelLibrary.DefaultCache);
            var books = cache.Books().Where(b => b != NovelLibrary.Sample).ToArray();
            var catalogs = books.Select(b => (b, chapters:cache.Catalog(b.Id))).Where(x => x.chapters.Length > 0).ToList();
            bool content = catalogs.Any(x => x.chapters.Any(c => cache.Content(x.b.Id, c.Id)?.Length > 0));
            Console.WriteLine($"Local shelf: {books.Length} books, {catalogs.Count} available catalogs, cached text readable: {content}"); return;
        }

        using var stop = new EventWaitHandle(false, EventResetMode.AutoReset);
        var dir = Directory.CreateTempSubdirectory("IdlePageSmoke");
        try {
            string path = Path.Combine(dir.FullName, "progress");
            void Entry(string key, string kind, object value) {
                var name = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key))) + ".json";
                File.WriteAllText(Path.Combine(dir.FullName, name), JsonSerializer.Serialize(new {version=1,key,kind,value}));
            }
            Entry("shelf:qidian","shelf",new {books=new[]{new {id="42",title="回归测试"}}});
            Entry("catalog:42","catalog",new {catalog=new {chapters=new[]{new {id="a",title="第一章",volume="上卷"},new {id="b",title="第二章",volume="下卷"}}}});
            Entry("chapter:42:a","chapter",new {text=string.Concat(Enumerable.Repeat("从这里开始。",60))});
            var lib = new NovelLibrary(dir.FullName);
            // A rejected command goes through WPF's real stdio client without ever launching Edge.
            using (var client = new OnlineReader(Path.Combine(dir.FullName,"pipe"))) {
                var rejected = client.Request("unknown");
                var timeout = System.Diagnostics.Stopwatch.StartNew();
                while (!rejected.IsCompleted && timeout.Elapsed < TimeSpan.FromSeconds(8)) {
                    System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle, () => {});
                    Thread.Sleep(10);
                }
                Check(rejected.IsCompletedSuccessfully && rejected.Result.Reason == "unknown-command" &&
                    File.Exists(Path.Combine(client.CompanionDirectory,"manifest.json")), "packaged bridge and WPF pipe");
            }
            var window = new ReaderWindow(new Options(0, .5, 360), stop, path, lib);
            var surface = (System.Windows.Controls.Grid)window.Content;
            var body = surface.Children.OfType<System.Windows.Controls.TextBlock>().Single();
            Check(surface.Background is null && body.Background is null, "no painted background behind text");
            var handle = new WindowInteropHelper(window).EnsureHandle();
            // Use a separate native host, as the real Codex window is outside WPF's ownership tree.
            var codexFixture = new Window { ShowActivated=false, ShowInTaskbar=false };
            var hostHandle = new WindowInteropHelper(codexFixture).EnsureHandle();
            var ownedPanel = new ReaderPanel(window,hostHandle);
            var panelHandle = new WindowInteropHelper(ownedPanel).EnsureHandle();
            Check(Native.GetWindow(panelHandle,4) == hostHandle,"panel is owned directly by the Codex host");
            Check(ReaderWindow.DesktopOwner(panelHandle,hostHandle) == hostHandle,"transient panel resolves to persistent host");
            ownedPanel.Close(); codexFixture.Close();
            var host = new Native.Rect { Right = 800, Bottom = 600 };
            var near = new Native.Point { X = 10, Y = 300 };
            window.Place(host, near, 1, 100);
            Native.GetWindowRect(handle, out var rect);
            Check(rect.Right - rect.Left == 24 && (Native.GetWindowLongW(handle,-20) & 0x20) != 0, $"collapsed hit transparency, width={rect.Right-rect.Left}, style={Native.GetWindowLongW(handle,-20):x}");
            window.Place(host, near, 1, 300);
            Native.GetWindowRect(handle, out rect);
            Check(rect.Right - rect.Left == 360 && (Native.GetWindowLongW(handle,-20) & 0x20) == 0, "hover expansion");
            Check(SendMessage(handle, 0x21, 0, 0) == 3, "no activation on mouse");
            SendMessage(handle, 0x8001, -120 << 16, 0);
            var bookmarkFile = Path.Combine(dir.FullName, "bookmarks.json");
            string bookmark = File.ReadAllText(bookmarkFile);
            Check(ReadingState.Load(bookmarkFile).Books[NovelLibrary.Sample.Id].Offset > 0, "wheel saves next offset");
            var away = new Native.Point { X = 700, Y = 50 };
            window.Place(host, away, 1, 500);
            Native.GetWindowRect(handle, out rect);
            Check(rect.Right - rect.Left == 24, "first outside sample collapses without a grace period");
            SendMessage(handle, 0x20A, -120 << 16, 0);
            Check(File.ReadAllText(bookmarkFile) == bookmark, "collapsed ignores wheel");
            // These are native wheel messages directed only at the test window.
            var markerPoint = (near.Y << 16) | near.X;
            Thread.Sleep(130); // Separate detents beyond the production wheel debounce.
            SendMessage(handle, 0x20A, 120 << 16, markerPoint);
            Check(body.Visibility == Visibility.Visible && window.FindBookmark(NovelLibrary.Sample.Id)?.Offset == 0,
                "wheel up on collapsed marker expands and goes back on the first detent");
            window.Place(host, near, 1, 920);
            Thread.Sleep(130);
            SendMessage(handle, 0x20A, -120 << 16, markerPoint);
            Check(File.ReadAllText(bookmarkFile) == bookmark, "wheel down on expanded marker returns to the next page");
            Thread.Sleep(130);
            SendMessage(handle, 0x20A, 120 << 16, (away.Y << 16) | away.X);
            Check(File.ReadAllText(bookmarkFile) == bookmark, "outside wheel passes through the expanded reader");
            window.Place(host, away, 1, 950);
            // Move the composer within the same host (side panel / multiline draft),
            // then change both monitor origin and DPI.
            foreach (var scale in new[] { 1d, 1.5d })
            {
                host = new Native.Rect { Left = -1200, Top = -200, Right = 800, Bottom = 600 };
                foreach (var frame in new[] { new Rect(-800,400,720,100), new Rect(-620,320,540,180) })
                {
                    window.Place(host, away, scale, 1000, frame);
                    Native.GetWindowRect(handle, out rect);
                    Check(Math.Abs(rect.Left + 7 * scale - frame.Left) <= 1 &&
                          Math.Abs(rect.Bottom + 4 * scale - frame.Top) <= 1, "marker follows composer in screen pixels");
                }
            }
            // Allow WPF to finish arranging between follow ticks, as on the desktop.
            var dpi = Native.GetDpiForWindow(handle) / 96d;
            var composer = new Rect(150, 480, 650, 100);
            var hover = new Native.Point { X = 152, Y = 468 };
            host = new Native.Rect { Right = 1000, Bottom = 800 };
            void Tick(long now) {
                window.Place(host, hover, dpi, now, composer);
                window.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, () => { });
            }
            Tick(1500); Tick(1750);
            var sizes = 0;
            HwndSource.FromHwnd(handle)!.AddHook((nint h, int msg, nint wp, nint lp, ref bool handled) => {
                if (msg == 5) sizes++;
                return 0;
            });
            Native.GetWindowRect(handle, out var initial);
            for (int tick = 1; tick <= 30; tick++) {
                Tick(1750 + 60 * tick);
                Native.GetWindowRect(handle, out rect);
                Check(rect.Equals(initial), $"stationary reader moved at {dpi:P0}: {initial.Top}/{initial.Bottom} -> {rect.Top}/{rect.Bottom}");
            }
            Check(sizes == 0, $"stationary reader resized {sizes} times at {dpi:P0}");
            Check(initial.Bottom == (int)Math.Round(composer.Top - 4 * dpi), "expanded bottom aligned in pixels");
            composer.Offset(80, -32);
            hover.X += 80; hover.Y -= 32;
            Tick(3700);
            Native.GetWindowRect(handle, out rect);
            Check(rect.Left == initial.Left + 80 && rect.Bottom == initial.Bottom - 32 &&
                  rect.Right - rect.Left == initial.Right - initial.Left, "expanded reader follows moved composer");
            Check(Native.GetForegroundWindow() != handle, "reading overlay never takes focus");
            void Open() {
                SendMessage(handle,0x8002,0,0);
                Check(window.OwnedWindows.OfType<ReaderPanel>().Single().IsVisible,"owned menu opened");
                Check(body.Visibility == Visibility.Collapsed,"right-click immediately hides reading text");
            }
            ReaderPanel Panel() => window.OwnedWindows.OfType<ReaderPanel>().Single();
            Open(); var panel = Panel(); Click(panel,"书架"); panel.Search.Text = "回归";
            window.Place(host, away, dpi, 3800, composer);
            Check(body.Visibility == Visibility.Collapsed, "bookshelf hides reading text");
            Tick(4000); Tick(4300);
            Check(body.Visibility == Visibility.Collapsed, "hover cannot expose text while browsing");
            Choose(panel, panel.Rows.Items.Cast<PanelRow>().Single());
            Check(panel.Heading.Text == "回归测试","shelf to catalog");
            Choose(panel, panel.Rows.Items.Cast<PanelRow>().Single(r => r.Chapter?.Id == "b"));
            Check(panel.Notice.IsVisible && panel.Notice.Text.Contains("未缓存") && window.CurrentBook == NovelLibrary.Sample,"missing content keeps old position");
            Choose(panel,panel.Rows.Items.Cast<PanelRow>().Single(r => r.Chapter?.Id == "a"));
            Check(window.CurrentBook.Id == "42" && !panel.IsVisible, "cached chapter opens");
            window.Place(host, away, dpi, 3900, composer);
            Check(body.Visibility == Visibility.Visible, "pinned chapter stays visible outside");
            Open(); panel = Panel(); Click(panel,"当前书目录");
            Check(((PanelRow)panel.Rows.Items[0]).Resume, "resume comes first");
            Choose(panel,(PanelRow)panel.Rows.Items[0]);
            Open(); panel = Panel(); Click(panel,"阅读样式…");
            Check(body.Visibility == Visibility.Collapsed && panel.StyleSample.IsVisible,"style preview uses its own sample");
            var sliders = Descendants(panel).OfType<Slider>().ToArray();
            sliders[1].Value=1; sliders[0].Value=180;
            Check(window.Settings.Lines == 1 && window.Settings.TextWidth == 180,"live style");
            Click(panel,"取消"); Check(window.Settings.Lines == 2 && window.Settings.TextWidth == 360,"cancel restores");
            Open(); panel = Panel(); Click(panel,"阅读样式…"); Descendants(panel).OfType<Slider>().First().Value=220;
            Click(panel,"完成");
            Check(JsonSerializer.Deserialize<Options>(File.ReadAllText(Path.Combine(dir.FullName,"settings.json"))).TextWidth == 220,"style persisted");
            Open(); panel = Panel(); Click(panel,"设置…");
            Check(panel.PrefetchCount.Value == 3, "existing settings default to three chapters");
            panel.PrefetchCount.Value = 9; Click(panel,"取消");
            Check(window.Settings.PrefetchChapters == 3, "cancel leaves prefetch horizon unchanged");
            Open(); panel = Panel(); Click(panel,"设置…"); panel.PrefetchCount.Value = 0; Click(panel,"保存");
            var settings = JsonSerializer.Deserialize<Options>(File.ReadAllText(Path.Combine(dir.FullName,"settings.json")));
            Check(settings.PrefetchChapters == 0 && settings.TextWidth == 220,"zero disables prefetch and preserves reading style");
            window.Close();
            var restored = new ReaderWindow(new Options(),stop,path,lib);
            Check(restored.CurrentBook.Id == "42" && restored.CurrentChapter.Id == "a","per-book restart");
            restored.Close();
            var paging = new ReadingPages();
            var sample = string.Concat(Enumerable.Repeat("测试🙂á第 123 段。",20));
            foreach (int lines in new[] {1,2,6}) {
                paging.Load(sample,0); paging.Layout(body,180,lines);
                var chunks = new List<string>();
                do { chunks.Add(paging.VisibleText); } while (paging.Move(1));
                Check(string.Concat(chunks) == sample && chunks.Count > 1,"no lost glyphs");
                for (int i = chunks.Count-2; i>=0; i--) Check(paging.Move(-1) && paging.VisibleText==chunks[i],"reverse page symmetry");
            }
        } finally { dir.Delete(true); }
        Console.WriteLine("PASS: transparent marker, hover, wheel, progress, collapse, focus, stable composer tracking, library navigation, style preview, bookmarks and pagination.");
    }
}
