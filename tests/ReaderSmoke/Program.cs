using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

class Smoke
{
    [DllImport("user32")] static extern nint SendMessage(nint hwnd, uint msg, nint wp, nint lp);
    static void Check(bool pass, string what) { if (!pass) throw new Exception(what); }

    [STAThread] static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var before = Native.GetForegroundWindow();
        using var stop = new EventWaitHandle(false, EventResetMode.AutoReset);
        var dir = Directory.CreateTempSubdirectory("IdlePageSmoke");
        try {
            string path = Path.Combine(dir.FullName, "progress");
            var window = new ReaderWindow(new Options(0, .5, 360), stop, path);
            window.BeginTracking();
            var handle = new WindowInteropHelper(window).Handle;
            var host = new Native.Rect { Right = 800, Bottom = 600 };
            var near = new Native.Point { X = 10, Y = 300 };
            window.Place(host, near, 1, 100);
            Native.GetWindowRect(handle, out var rect);
            Check(rect.Right - rect.Left == 24 && (Native.GetWindowLongW(handle,-20) & 0x20) != 0, $"collapsed hit transparency, width={rect.Right-rect.Left}, style={Native.GetWindowLongW(handle,-20):x}");
            window.Place(host, near, 1, 300);
            Native.GetWindowRect(handle, out rect);
            Check(rect.Right - rect.Left == 360 && (Native.GetWindowLongW(handle,-20) & 0x20) == 0, "hover expansion");
            Check(SendMessage(handle, 0x21, 0, 0) == 3, "no activation on mouse");
            SendMessage(handle, 0x20A, -120 << 16, 0);
            Check(File.ReadAllText(path) == "1", "wheel saves next segment");
            var away = new Native.Point { X = 700, Y = 50 };
            window.Place(host, away, 1, 500);
            window.Place(host, away, 1, 900);
            Native.GetWindowRect(handle, out rect);
            Check(rect.Right - rect.Left == 24, "leave collapses");
            SendMessage(handle, 0x20A, -120 << 16, 0);
            Check(File.ReadAllText(path) == "1", "collapsed ignores wheel");
            Check(Native.GetForegroundWindow() == before, "foreground preserved");
            window.Close();
        } finally { dir.Delete(true); }
        Console.WriteLine("PASS: transparent marker, hover, wheel, progress, collapse and focus.");
    }
}
