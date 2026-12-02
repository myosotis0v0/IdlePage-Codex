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
    static readonly string[] Pages = [
        "巷口的钟慢了两分钟。每天下班，她都能赶在最后一声钟响前走到桥上。",
        "今天桥上多了一把蓝伞，伞下压着一张旧车票。她认得背面那个歪歪扭扭的站名。",
        "河面上传来船铃。她把票翻过来，发车时间正好是两分钟以后。",
        "再抬头时，那座拆了十年的小站亮起了一盏灯。"
    ];
    readonly Options options;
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
    Native.Rect wheelBounds;
    bool expanded, pinned, concealed, hotkeyRegistered;
    long since, lastWheel;
    int page, wheelRemainder;
    double expandedHeight = 24;
    KeyGesture? toggle;

    internal ReaderWindow(Options options, EventWaitHandle stop, string? progressPath = null)
    {
        this.options = options;
        wheelHook = RouteWheel;
        this.stop = stop;
        progressFile = progressPath ?? Path.Combine(Program.Storage, "sample-position");
        if (File.Exists(progressFile) && int.TryParse(File.ReadAllText(progressFile), out var saved))
            page = Math.Clamp(saved, 0, Pages.Length - 1);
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
        body.Text = Pages[page];
        body.Opacity = Math.Clamp(options.TextOpacity, .1, 1);
        body.Visibility = Visibility.Collapsed;
        surface.Children.Add(body);
        Content = surface;
        MouseLeftButtonDown += (_, e) => { if (expanded) { pinned = !pinned; e.Handled = true; } };
        SourceInitialized += (_, _) => {
            handle = new WindowInteropHelper(this).Handle;
            Native.SetWindowLongW(handle, -20, Native.GetWindowLongW(handle, -20) | 0x08000000 | 0x80);
            HwndSource.FromHwnd(handle)!.AddHook(HandleMessage);
        };
        timer.Tick += (_, _) => Follow();
        Closed += (_, _) => { RemoveWheelHook(); timer.Stop(); };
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

    void Follow()
    {
        if (stop.WaitOne(0)) { Application.Current.Shutdown(); return; }
        var foreground = Native.GetForegroundWindow();
        if (foreground != lastForeground)
        {
            lastForeground = foreground;
            if (foreground != 0 && IsDesktop(foreground)) {
                host = foreground;
                new WindowInteropHelper(this).Owner = host;
            }
            SetHotkeyActive(host != 0 && foreground == host);
        }
        if (host != 0 && !Native.IsWindow(host)) { Application.Current.Shutdown(); return; }
        if (host == 0 || foreground != host || Native.IsIconic(host) || concealed)
        {
            if (IsVisible) Hide();
            pinned = false; Expand(false); since = 0;
            return;
        }
        if (!Native.GetWindowRect(host, out var bounds) || !Native.GetCursorPos(out var cursor)) return;
        long now = Environment.TickCount64;
        if (options.FollowComposer && !UpdateComposer(now, bounds))
        {
            if (IsVisible) Hide();
            pinned = false; Expand(false); since = 0;
            return;
        }
        Place(bounds, cursor, Math.Max(1, Native.GetDpiForWindow(host)) / 96d, now, composer);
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
        if ((!expanded && inside) || (expanded && !pinned && !inside))
        {
            if (since == 0) since = now;
            if (now - since >= (expanded ? 360 : 180)) { Expand(!expanded); since = 0; }
        }
        else since = 0;
        if (expanded) {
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
        if (expanded && host != 0 && Native.GetWindowRect(handle, out wheelBounds))
        {
            // Route only within the text block; all its inter-glyph pixels have zero alpha.
            wheelBounds.Left += (int)Math.Round(body.Margin.Left * scale);
            wheelBounds.Right = Math.Min(wheelBounds.Right, wheelBounds.Left + (int)Math.Ceiling(body.ActualWidth * scale));
            if (wheelHandle == 0) wheelHandle = Native.SetWindowsHookExW(14, wheelHook, Native.GetModuleHandleW(null), 0);
        }
    }

    void Expand(bool value)
    {
        if (expanded == value) return;
        expanded = value;
        if (!value) RemoveWheelHook();
        ApplyInputStyle();
        body.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        wheelRemainder = 0;
    }

    void RemoveWheelHook()
    {
        if (wheelHandle != 0) Native.UnhookWindowsHookEx(wheelHandle);
        wheelHandle = 0;
    }

    nint RouteWheel(int code, nint message, nint data)
    {
        if (code >= 0 && message == 0x20A && Native.GetForegroundWindow() == host)
        {
            var point = Marshal.PtrToStructure<Native.Point>(data);
            if (point.X >= wheelBounds.Left && point.X < wheelBounds.Right &&
                point.Y >= wheelBounds.Top && point.Y < wheelBounds.Bottom)
            {
                // Post and return immediately so the global input callback never performs I/O.
                if (Native.PostMessageW(handle, 0x8001, Marshal.ReadInt32(data, 8), 0)) return 1;
            }
        }
        return Native.CallNextHookEx(0, code, message, data);
    }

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
        if ((msg == 0x8001 || msg == 0x20A) && expanded && IsVisible) {
            wheelRemainder += (short)((long)wp >> 16);
            if (Math.Abs(wheelRemainder) >= 120) {
                int delta = -Math.Sign(wheelRemainder);
                wheelRemainder = 0;
                var now = Environment.TickCount64;
                if (now - lastWheel >= 120) {
                    lastWheel = now;
                    var next = Math.Clamp(page + delta, 0, Pages.Length - 1);
                    if (next != page) {
                        page = next; body.Text = Pages[page];
                        var temp = progressFile + ".tmp";
                        File.WriteAllText(temp, page.ToString());
                        File.Move(temp, progressFile, true);
                    }
                }
            }
            handled = true;
        }
        return 0;
    }
}
