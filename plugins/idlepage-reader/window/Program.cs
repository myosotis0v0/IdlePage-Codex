using System.IO;
using System.Text.Json;
using System.Windows;

internal sealed record Options(double AnchorX = .41, double AnchorY = .86, double TextWidth = 400,
    double TextOpacity = .86, string ToggleKey = "Ctrl+Alt+H", bool FollowComposer = true, int Lines = 2, double FontSize = 14,
    int PrefetchChapters = 3)
{
    internal const int MaxPrefetchChapters = 20;
}

internal static class Program
{
    internal static string Storage => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IdlePage-Codex", "prototype");
    [STAThread]
    static void Main()
    {
        using var instance = new Mutex(true, @"Local\IdlePageCodexReader", out var first);
        if (!first) return;
        using var stop = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\IdlePageCodexStop");
        Directory.CreateDirectory(Storage);
        var path = Path.Combine(Storage, "settings.json");
        var options = new Options();
        try
        {
            if (File.Exists(path)) options = JsonSerializer.Deserialize<Options>(File.ReadAllText(path)) ?? options;
            else File.WriteAllText(path, JsonSerializer.Serialize(options, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (JsonException) { /* Use defaults for a malformed preference file. */ }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var reader = new ReaderWindow(options, stop);
        reader.BeginTracking();
        app.Run();
    }
}
