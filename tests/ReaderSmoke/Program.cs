using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

class Smoke
{
    [DllImport("user32")] static extern nint SendMessage(nint hwnd, uint msg, nint wp, nint lp);
    static void Check(bool pass, string what) { if (!pass) throw new Exception(what); }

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
        var before = Native.GetForegroundWindow();
        using var stop = new EventWaitHandle(false, EventResetMode.AutoReset);
        var dir = Directory.CreateTempSubdirectory("IdlePageSmoke");
        try {
            string path = Path.Combine(dir.FullName, "progress");
            var window = new ReaderWindow(new Options(0, .5, 360), stop, path);
            var surface = (System.Windows.Controls.Grid)window.Content;
            var body = surface.Children.OfType<System.Windows.Controls.TextBlock>().Single();
            Check(surface.Background is null && body.Background is null, "no painted background behind text");
            var handle = new WindowInteropHelper(window).EnsureHandle();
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
            Check(File.ReadAllText(path) == "1", "wheel saves next segment");
            var away = new Native.Point { X = 700, Y = 50 };
            window.Place(host, away, 1, 500);
            window.Place(host, away, 1, 900);
            Native.GetWindowRect(handle, out rect);
            Check(rect.Right - rect.Left == 24, "leave collapses");
            SendMessage(handle, 0x20A, -120 << 16, 0);
            Check(File.ReadAllText(path) == "1", "collapsed ignores wheel");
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
            Check(Native.GetForegroundWindow() == before, "foreground preserved");
            window.Close();
        } finally { dir.Delete(true); }
        Console.WriteLine("PASS: transparent marker, hover, wheel, progress, collapse, focus and stable composer tracking.");
    }
}
