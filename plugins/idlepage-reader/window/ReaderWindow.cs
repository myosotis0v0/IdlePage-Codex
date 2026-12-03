using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Rectangle = System.Windows.Shapes.Rectangle;
using System.Windows.Threading;

internal sealed class ReaderWindow : Window
{
    Options options;
    internal Options Settings => options;
    internal FontWeight ReaderWeight => body.FontWeight;
    internal NovelLibrary Library { get; }
    internal OnlineReader? Online { get; }
    internal string OnlineMessage { get; private set; } = "";
    internal event Action? OnlineChanged;
    int onlineRevision;
    bool foregroundFetch, prefetchRunning;
    (string Book,string Chapter)? warmed;
    (Book Book,Bookmark Mark)? restoreOnline;
    internal Book CurrentBook { get; private set; } = NovelLibrary.Sample;
    internal Chapter CurrentChapter { get; private set; } = NovelLibrary.SampleCatalog[0];
    readonly ReadingPages pages = new();
    ReadingState state;
    ReaderPanel? panel;
    Native.Rect readingBounds, hostBounds;
    bool rightPressed;
    long noticeUntil;
    double layoutWidth;
    readonly ComposerLocator locator = new();
    Task<Rect?>? locating;
    nint lookupHost;
    long nextLookup;
    Rect? composer;
    readonly EventWaitHandle stop;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(60) };
    readonly Grid surface = new();
    readonly TextBlock body = new() {
        FontFamily = new FontFamily("Segoe UI, Noto Sans SC, Microsoft YaHei UI"), FontSize = 14,
        // WPF selects a discrete face for this variable font. This weight matches
        // the CJK strokes of the Chromium activity label in the desktop composite.
        FontWeight = FontWeight.FromOpenTypeWeight(450),
        Language = System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN"),
        LineHeight = 21, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        // Calibrated on a displayed layered window; offscreen rendering is darker.
        Foreground = new SolidColorBrush(Color.FromArgb(103, 255, 255, 255)), TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
        Margin = new Thickness(24, 0, 4, 0)
    };
    readonly string progressFile;
    nint handle, host, lastForeground;
    readonly Native.MouseHook wheelHook;
    nint wheelHandle;
    Native.Rect markerBounds, wheelBounds;
    bool expanded, pinned, concealed, hotkeyRegistered;
    bool leavePosted;
    bool CollapseOnLeave => expanded && !pinned && panel == null;
    long since, lastWheel;
    int wheelRemainder;
    double expandedHeight = 24;
    KeyGesture? toggle;

    internal ReaderWindow(Options options, EventWaitHandle stop, string? progressPath = null, NovelLibrary? library = null)
    {
        this.options = options;
        wheelHook = RouteWheel;
        this.stop = stop;
        var directory = progressPath == null ? Program.Storage : Path.GetDirectoryName(progressPath)!;
        progressFile = Path.Combine(directory, "bookmarks.json");
        Library = library ?? new NovelLibrary(Path.Combine(directory,"reading-cache"),NovelLibrary.DefaultCache);
        if (progressPath == null) {
            Online = new OnlineReader(directory);
            Online.Status += status => SetOnlineMessage(OnlineReader.Message(status));
        }
        state = ReadingState.Load(progressFile);
        var last = Library.Books().FirstOrDefault(b => b.Id == state.LastBook);
        bool restored = last != null && FindBookmark(last.Id) is {} mark &&
            Library.Catalog(last.Id).FirstOrDefault(c => c.Id == mark.ChapterId) is {} chapter &&
            LoadChapter(last, chapter, mark.Offset);
        if (!restored) {
            if (Online != null && state.LastBook is {} id && id != NovelLibrary.Sample.Id && FindBookmark(id) is {} saved)
                restoreOnline = (last ?? new Book(id,"上次阅读"),saved);
            int legacy = 0;
            try { int.TryParse(File.ReadAllText(progressPath ?? Path.Combine(directory, "sample-position")), out legacy); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            legacy = Math.Clamp(legacy, 0, 3);
            LoadChapter(NovelLibrary.Sample, NovelLibrary.SampleCatalog[legacy / 2],
                legacy % 2 == 0 ? 0 : NovelLibrary.Paragraphs[legacy - 1].Length + 1);
        }
        try { toggle = new KeyGestureConverter().ConvertFromInvariantString(options.ToggleKey) as KeyGesture; }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or FormatException) { }
        Title = "IdlePage Reader";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        Width = 24; Height = 20;
        surface.Children.Add(new Rectangle { Width = 10, Height = 2, RadiusX = 1, RadiusY = 1,
            Margin = new Thickness(7, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom, RenderTransform = new TranslateTransform(0, -9),
            Fill = new SolidColorBrush(Color.FromArgb(128, 140, 145, 150)) });
        ApplyStyle(options);
        body.Visibility = Visibility.Collapsed;
        surface.Children.Add(body);
        Content = surface;
        MouseLeftButtonDown += (_, e) => { if (panel != null) panel.Close(); else if (expanded) { pinned = !pinned; e.Handled = true; } };
        SourceInitialized += (_, _) => {
            handle = new WindowInteropHelper(this).Handle;
            Native.SetWindowLongW(handle, -20, Native.GetWindowLongW(handle, -20) | 0x08000000 | 0x80);
            HwndSource.FromHwnd(handle)!.AddHook(HandleMessage);
        };
        timer.Tick += (_, _) => Follow();
        Closed += (_, _) => { RemoveWheelHook(); timer.Stop(); Online?.Dispose(); };
    }

    internal Bookmark? FindBookmark(string book) => state.Books.GetValueOrDefault(book);

    void SetOnlineMessage(string text) { OnlineMessage = text; OnlineChanged?.Invoke(); }

    internal async Task<OnlineReply> Fetch(string kind, string? book = null, string? chapter = null)
    {
        if (Online == null) return new(false,null,null,"offline");
        int revision = ++onlineRevision;
        foregroundFetch = kind != "warm";
        prefetchRunning = kind == "warm";
        if (foregroundFetch) SetOnlineMessage("正在获取在线内容…");
        var reply = await Online.Request(kind,book,chapter,kind == "warm" ? options.PrefetchChapters : null);
        if (revision != onlineRevision) return new(false,null,null,"cancelled");
        foregroundFetch = false; prefetchRunning = false;
        var message = !reply.Ok ? OnlineReader.Message(reply.Reason) :
            reply.Skipped != null ? $"已跳过无法读取的章节 · {reply.Skipped}" : "";
        if (kind != "warm" || message.Length != 0 || OnlineMessage == OnlineReader.Message("loading")) SetOnlineMessage(message);
        if (message.Length != 0) ShowNotice(message);
        return reply;
    }

    internal async Task BrowserCommand(string kind)
    {
        if (Online == null) return;
        if (kind == "retry") {
            if (options.PrefetchChapters == 0) SetOnlineMessage("预取已关闭，可在设置中调整。");
            else if (CurrentBook == NovelLibrary.Sample) SetOnlineMessage("请先选择在线书籍。");
            else { warmed = null; Warm(); }
            return;
        }
        if (kind == "cancel") {
            onlineRevision++; foregroundFetch = false; prefetchRunning = false;
            warmed = (CurrentBook.Id,CurrentChapter.Id);
        }
        var reply = await Online.Request(kind);
        SetOnlineMessage(reply.Ok ? kind switch {
            "setup" => $"请在专用 Edge 加载已复制目录：{Online.CompanionDirectory}",
            "cancel" => "任务已取消。", "show" => "已显示专用浏览器。", _ => "已隐藏专用浏览器。"
        } : OnlineReader.Message(reply.Reason));
    }

    void Warm()
    {
        if (restoreOnline is {} resume && !foregroundFetch) {
            restoreOnline = null;
            ShowNotice("正在恢复上次阅读…");
            _ = FetchChapter(resume.Book,new Chapter(resume.Mark.ChapterId,resume.Mark.Title,""),resume.Mark.Offset);
            return;
        }
        var key = (CurrentBook.Id,CurrentChapter.Id);
        if (Online == null || options.PrefetchChapters == 0 || CurrentBook == NovelLibrary.Sample || warmed == key || foregroundFetch) return;
        warmed = key;
        _ = Fetch("warm",CurrentBook.Id,CurrentChapter.Id);
    }

    internal async Task<bool> FetchChapter(Book book, Chapter chapter, int offset, bool force = false)
    {
        var result = await Fetch(force ? "refreshChapter" : "chapter",book.Id,chapter.Id);
        if (!result.Ok) return false;
        var actual = Library.Catalog(book.Id).FirstOrDefault(c => c.Id == result.Chapter);
        if (actual == null || !ReadChapter(book,actual,actual.Id == chapter.Id ? offset : 0)) return false;
        if (result.Skipped != null) ShowNotice($"已跳过 · {result.Skipped}");
        return true;
    }

    bool LoadChapter(Book book, Chapter chapter, int offset)
    {
        var text = Library.Content(book.Id, chapter.Id);
        if (string.IsNullOrWhiteSpace(text)) return false;
        pages.Load(text, offset); CurrentBook = book; CurrentChapter = chapter;
        noticeUntil = 0;
        return true;
    }

    internal bool ReadChapter(Book book, Chapter chapter, int offset)
    {
        if (!LoadChapter(book, chapter, offset)) return false;
        restoreOnline = null;
        if (offset == int.MaxValue) pages.LastPage();
        if (foregroundFetch) { onlineRevision++; foregroundFetch = false; if (Online != null) _ = Online.Request("cancel"); }
        warmed = null;
        UpdateText(layoutWidth); Expand(true); pinned = true; SavePosition();
        return true;
    }

    void SavePosition()
    {
        state.Books[CurrentBook.Id] = new(CurrentChapter.Id, CurrentChapter.Title, pages.Offset, pages.Percent);
        state = state with { LastBook = CurrentBook.Id };
        try { ReadingState.Write(progressFile, state); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ShowNotice("书签保存失败"); }
    }

    void Turn(int direction)
    {
        if (pages.Move(direction)) { noticeUntil = 0; UpdateText(layoutWidth); SavePosition(); return; }
        var chapters = Library.Catalog(CurrentBook.Id);
        var at = Array.FindIndex(chapters, c => c.Id == CurrentChapter.Id);
        var index = at + direction;
        if (at < 0 || index < 0 || index >= chapters.Length) return;
        if (!LoadChapter(CurrentBook, chapters[index], direction < 0 ? int.MaxValue : 0)) {
            if (Online != null) {
                if (!foregroundFetch) _ = FetchChapter(CurrentBook,chapters[index],direction < 0 ? int.MaxValue : 0);
                ShowNotice("正在获取正文…"); return;
            }
            ShowNotice($"此章未缓存 · {chapters[index].Title}"); return;
        }
        if (direction < 0) pages.LastPage();
        UpdateText(layoutWidth); SavePosition();
    }

    void ShowNotice(string message)
    {
        body.Text = message; noticeUntil = Environment.TickCount64 + 2200;
    }

    void UpdateText(double width)
    {
        layoutWidth = width;
        pages.Layout(body, width, options.Lines);
        if (Environment.TickCount64 >= noticeUntil) body.Text = pages.VisibleText;
    }

    internal void ApplyStyle(Options value)
    {
        options = value with { PrefetchChapters = Math.Clamp(value.PrefetchChapters,0,Options.MaxPrefetchChapters),
            Lines = Math.Clamp(value.Lines, 1, 6), FontSize = Math.Clamp(value.FontSize, 10, 24),
            TextWidth = Math.Clamp(value.TextWidth, 160, 900), TextOpacity = Math.Clamp(value.TextOpacity, .1, 1) };
        body.FontSize = options.FontSize; body.LineHeight = options.FontSize * 1.5;
        body.Opacity = options.TextOpacity;
        UpdateText(options.TextWidth);
    }

    internal bool SaveStyle()
    {
        try { ReadingState.Write(Path.Combine(Path.GetDirectoryName(progressFile)!, "settings.json"), options); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ShowNotice("样式保存失败，请检查本地设置目录"); return false; }
    }

    internal bool SavePrefetch(int count)
    {
        count = Math.Clamp(count,0,Options.MaxPrefetchChapters);
        if (count == options.PrefetchChapters) return true;
        var original = options;
        options = options with { PrefetchChapters = count };
        if (!SaveStyle()) { options = original; return false; }
        if (prefetchRunning && Online != null) {
            onlineRevision++; prefetchRunning = false; _ = Online.Request("cancel");
        }
        warmed = null; // Recompute against the current chapter on the next reading tick.
        return true;
    }

    internal void OpenPanel()
    {
        if (panel != null || !IsVisible) return;
        Expand(false);
        var opened = new ReaderPanel(this, host); panel = opened;
        var owner = host;
        opened.Closing += (_, _) => {
            // For Esc or an accepted action, transfer activation before destroying
            // the active HWND. A click into another application already has a destination.
            if (owner != 0 && Native.IsWindow(owner) && Native.GetForegroundWindow() == opened.Handle)
                Native.SetForegroundWindow(owner);
        };
        opened.Closed += (_, _) => {
            panel = null; since = 0;
            if (host != 0) Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => {
                if (Native.GetForegroundWindow() == handle && Native.IsWindow(host)) Native.SetForegroundWindow(host);
                if (Native.GetForegroundWindow() == host) { Follow(); RaiseReader(); }
            }));
        };
        opened.SizeChanged += (_, _) => PositionPanel();
        PositionPanel();
        opened.Show(); opened.Activate(); PositionPanel();
    }

    internal void PositionPanel()
    {
        if (panel == null || !Native.GetWindowRect(handle, out var r)) return;
        var dpi = Math.Max(1, Native.GetDpiForWindow(handle)) / 96d;
        var w = (int)Math.Ceiling(panel.Width * dpi);
        var h = (int)Math.Ceiling((panel.ActualHeight > 1 ? panel.ActualHeight : 100) * dpi);
        var x = Math.Clamp(r.Left, hostBounds.Left, Math.Max(hostBounds.Left, hostBounds.Right - w));
        var y = Math.Max(hostBounds.Top, markerBounds.Top - h - (int)Math.Round(3 * dpi));
        if (!panel.IsVisible) { panel.Left = x / dpi; panel.Top = y / dpi; return; }
        if (Native.GetWindowRect(panel.Handle, out var current) && (current.Left != x || current.Top != y))
            Native.SetWindowPos(panel.Handle, 0, x,y,0,0,0x15);
    }

    internal void BeginTracking()
    {
        new WindowInteropHelper(this).EnsureHandle();
        timer.Start();
    }

    static bool IsDesktop(nint window)
    {
        Native.GetWindowThreadProcessId(window, out var pid);
        try
        {
            using var process = Process.GetProcessById(pid);
            if (!(process.ProcessName.Equals("ChatGPT", StringComparison.OrdinalIgnoreCase) ||
                  process.ProcessName.Equals("Codex", StringComparison.OrdinalIgnoreCase))) return false;
            var path = process.MainModule?.FileName ?? "";
            return path.Contains(@"\WindowsApps\OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) ||
                   path.Contains(@"\OpenAI\Codex\", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
    }

    internal static nint DesktopOwner(nint window, nint knownHost)
    {
        var candidate = window;
        for (var owner = Native.GetWindow(window,4); owner != 0; owner = Native.GetWindow(owner,4)) {
            if (owner == knownHost) return owner;
            if (Native.IsWindowVisible(owner) && IsDesktop(owner)) candidate = owner;
        }
        return candidate;
    }

    void Follow()
    {
        if (stop.WaitOne(0)) { Application.Current.Shutdown(); return; }
        var foreground = Native.GetForegroundWindow();
        if (host != 0 && !Native.IsWindow(host)) { Application.Current.Shutdown(); return; }
        if (foreground == 0) return; // WM_ACTIVATE can briefly have no destination.
        var changedForeground = foreground != lastForeground;
        if (changedForeground)
        {
            lastForeground = foreground;
            if (foreground != host && IsDesktop(foreground)) {
                // Owned Codex popups are transient. Closing one must not end the reader's lifetime.
                host = DesktopOwner(foreground,host);
                new WindowInteropHelper(this).Owner = host;
            }
            SetHotkeyActive(host != 0 && (foreground == host || foreground == panel?.Handle));
        }
        if (host == 0 || (foreground != host && foreground != panel?.Handle) || Native.IsIconic(host) || concealed)
        {
            panel?.Close(); RemoveWheelHook();
            if (IsVisible) Hide();
            pinned = false; Expand(false); since = 0;
            return;
        }
        if (!Native.GetWindowRect(host, out var bounds) || !Native.GetCursorPos(out var cursor)) return;
        long now = Environment.TickCount64;
        if (options.FollowComposer && !UpdateComposer(now, bounds))
        {
            panel?.Close(); RemoveWheelHook();
            if (IsVisible) Hide();
            pinned = false; Expand(false); since = 0;
            return;
        }
        bool reshow = !IsVisible;
        Place(bounds, cursor, Math.Max(1, Native.GetDpiForWindow(host)) / 96d, now, composer);
        if ((changedForeground || reshow) && foreground == host) RaiseReader();
    }

    void RaiseReader()
    {
        if (IsVisible && panel == null && Native.GetForegroundWindow() == host)
            Native.SetWindowPos(handle, 0, 0, 0, 0, 0, 0x13); // HWND_TOP, no activation or geometry change.
    }

    bool UpdateComposer(long now, Native.Rect bounds)
    {
        if (lookupHost != host) composer = null;
        if (locating is { IsCompleted: true })
        {
            composer = lookupHost == host && locating.IsCompletedSuccessfully ? locating.Result : null;
            locating = null;
            nextLookup = now + (composer.HasValue ? 100 : 400);
        }
        if (locating is null && (lookupHost != host || now >= nextLookup))
        {
            lookupHost = host;
            var window = host;
            locating = Task.Run(() => locator.Locate(window));
        }
        return composer is Rect r && r.Left >= bounds.Left - 1 && r.Top >= bounds.Top &&
               r.Right <= bounds.Right + 1 && r.Top < bounds.Bottom;
    }

    internal void Place(Native.Rect bounds, Native.Point cursor, double scale, long now, Rect? composerBounds = null)
    {
        hostBounds = bounds;
        var available = Math.Max(24, (bounds.Right - bounds.Left) / scale);
        var width = Math.Min(Math.Clamp(options.TextWidth, 160, 900), available);
        if (composerBounds is Rect frame)
            width = Math.Min(width, Math.Max(24, frame.Width / scale));
        // Keep the marker stationary while expanding, including near the right edge.
        var x = Math.Min(bounds.Left + (bounds.Right - bounds.Left) * Math.Clamp(options.AnchorX, 0, 1), bounds.Right - width * scale);
        var center = Math.Clamp(bounds.Top + (bounds.Bottom - bounds.Top) * Math.Clamp(options.AnchorY, 0, 1),
            bounds.Top + Math.Min(40 * scale, (bounds.Bottom - bounds.Top) / 2d),
            bounds.Bottom - Math.Min(40 * scale, (bounds.Bottom - bounds.Top) / 2d));
        // Keep the lower edge fixed so expansion grows upwards, clear of input.
        var bottom = composerBounds?.Top - 4 * scale ?? center + 10 * scale;
        if (composerBounds is Rect anchor)
            x = Math.Clamp(anchor.Left - 7 * scale, bounds.Left, Math.Max(bounds.Left, bounds.Right - width * scale));
        var dx = (cursor.X - x) / scale;
        var aboveBottom = (bottom - cursor.Y) / scale;
        var inside = dx >= 0 && dx <= (expanded ? width : 24) && aboveBottom >= 0 && aboveBottom <= (expanded ? expandedHeight : 20);
        if (!expanded && pinned && panel == null) Expand(true);
        else if (!expanded && inside && panel == null)
        {
            if (since == 0) since = now;
            if (now - since >= 180) { Expand(true); since = 0; }
        }
        else {
            since = 0;
            if (!inside && CollapseOnLeave) Expand(false);
        }
        if (expanded) {
            if (panel == null) Warm();
            UpdateText(width);
            body.Measure(new Size(width, double.PositiveInfinity));
            expandedHeight = Math.Max(24, Math.Ceiling(body.DesiredSize.Height) + 4);
        }
        if (!IsVisible) { Show(); ApplyInputStyle(); }
        // Give the HWND one integer rectangle. WPF Width/Height setters would
        // resize it again with different rounding on fractional-DPI displays.
        var pixelWidth = (int)Math.Ceiling((expanded ? width : 24) * scale);
        var pixelHeight = (int)Math.Ceiling((expanded ? expandedHeight : 20) * scale);
        var left = (int)Math.Round(x);
        var top = Math.Max(bounds.Top, (int)Math.Round(bottom) - pixelHeight);
        if (!Native.GetWindowRect(handle, out var current) || current.Left != left || current.Top != top ||
            current.Right != left + pixelWidth || current.Bottom != top + pixelHeight)
            Native.SetWindowPos(handle, 0, left, top, pixelWidth, pixelHeight, 0x14);
        if (Native.GetWindowRect(handle, out readingBounds))
        {
            markerBounds = readingBounds;
            markerBounds.Right = Math.Min(markerBounds.Right, markerBounds.Left + (int)Math.Ceiling(24 * scale));
            markerBounds.Top = Math.Max(markerBounds.Top, readingBounds.Bottom - (int)Math.Ceiling(20 * scale));
            if (!expanded) layoutWidth = width;
            wheelBounds = readingBounds;
            wheelBounds.Left += (int)Math.Round(body.Margin.Left * scale);
            wheelBounds.Right = Math.Min(wheelBounds.Right, wheelBounds.Left + (int)Math.Ceiling(body.ActualWidth * scale));
            if (host != 0 && wheelHandle == 0) wheelHandle = Native.SetWindowsHookExW(14, wheelHook, Native.GetModuleHandleW(null), 0);
        }
        PositionPanel();
    }

    void Expand(bool value)
    {
        value = value && panel == null;
        if (expanded == value) return;
        expanded = value;
        ApplyInputStyle();
        body.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        wheelRemainder = 0;
    }

    void RemoveWheelHook()
    {
        if (wheelHandle != 0) Native.UnhookWindowsHookEx(wheelHandle);
        wheelHandle = 0; rightPressed = false;
    }

    nint RouteWheel(int code, nint message, nint data)
    {
        // The transparent gaps between glyphs are part of the reading area.
        // WPF MouseLeave alone cannot track its outer edge.
        if (code >= 0 && message == 0x200 && CollapseOnLeave && !leavePosted &&
            !ContainsPoint(readingBounds, Marshal.PtrToStructure<Native.Point>(data)))
            leavePosted = Native.PostMessageW(handle, 0x8003, 0, 0);
        if (code >= 0 && message == 0x205 && rightPressed) {
            rightPressed = false;
            Native.PostMessageW(handle, 0x8002, 0, 0);
            return 1;
        }
        if (code >= 0 && (message == 0x204 || message == 0x20A) && panel == null && Native.GetForegroundWindow() == host)
        {
            var point = Marshal.PtrToStructure<Native.Point>(data);
            if (message == 0x204 && point.X >= readingBounds.Left && point.X < readingBounds.Right &&
                point.Y >= readingBounds.Top && point.Y < readingBounds.Bottom) { rightPressed = true; return 1; }
            if (message == 0x20A && AcceptsWheel(point))
            {
                // Post and return immediately so the global input callback never performs I/O.
                if (Native.PostMessageW(handle, 0x8001, Marshal.ReadInt32(data, 8), ContainsPoint(markerBounds, point) ? 1 : 0)) return 1;
            }
        }
        return Native.CallNextHookEx(0, code, message, data);
    }

    static bool ContainsPoint(Native.Rect bounds, Native.Point point) =>
        point.X >= bounds.Left && point.X < bounds.Right && point.Y >= bounds.Top && point.Y < bounds.Bottom;

    bool AcceptsWheel(Native.Point point) =>
        ContainsPoint(markerBounds, point) || (expanded && ContainsPoint(wheelBounds, point));

    void ApplyInputStyle()
    {
        // WPF rebuilds the extended styles during Show().
        int style = Native.GetWindowLongW(handle, -20) | 0x08000000 | 0x80;
        Native.SetWindowLongW(handle, -20, expanded ? style & ~0x20 : style | 0x20);
    }

    void SetHotkeyActive(bool active)
    {
        if (!active && hotkeyRegistered) { Native.UnregisterHotKey(handle, 1); hotkeyRegistered = false; }
        if (active && !hotkeyRegistered && toggle != null)
            hotkeyRegistered = Native.RegisterHotKey(handle, 1, 0x4000 | (uint)toggle.Modifiers,
                (uint)KeyInterop.VirtualKeyFromKey(toggle.Key));
    }

    nint HandleMessage(nint hwnd, int msg, nint wp, nint lp, ref bool handled)
    {
        if (msg == 0x21) { handled = true; return 3; } // MA_NOACTIVATE
        if (msg == 0x312 && wp == 1) { concealed = !concealed; Follow(); handled = true; }
        if (msg == 0x8002 && IsVisible) { OpenPanel(); handled = true; }
        if (msg == 0x8003) {
            leavePosted = false;
            if (IsVisible && CollapseOnLeave && Native.GetCursorPos(out var cursor) && !ContainsPoint(readingBounds, cursor)) {
                Expand(false);
                Follow();
            }
            handled = true;
        }
        if ((msg == 0x8001 || msg == 0x20A) && IsVisible && panel == null && (host == 0 || Native.GetForegroundWindow() == host)) {
            if (msg == 0x20A) {
                var point = new Native.Point { X = (short)(long)lp, Y = (short)((long)lp >> 16) };
                if (!AcceptsWheel(point)) return 0;
            } else if (!expanded && lp == 0) return 0;
            if (!expanded) { Expand(true); UpdateText(layoutWidth); since = 0; }
            wheelRemainder += (short)((long)wp >> 16);
            if (Math.Abs(wheelRemainder) >= 120) {
                int delta = -Math.Sign(wheelRemainder);
                wheelRemainder = 0;
                var now = Environment.TickCount64;
                if (now - lastWheel >= 120) {
                    lastWheel = now;
                    Turn(delta);
                }
            }
            handled = true;
        }
        return 0;
    }
}
