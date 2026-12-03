using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;

internal sealed record OnlineReply(bool Ok, string? Chapter, string? Skipped, string? Reason);
internal sealed class OnlineReader : IDisposable
{
    readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
    readonly Dictionary<long,TaskCompletionSource<OnlineReply>> pending = [];
    readonly string storage;
    Process? process;
    long next;
    bool disposed;
    internal event Action<string>? Status;
    internal OnlineReader(string storage) => this.storage = storage;
    internal string CompanionDirectory => Path.Combine(storage,"companion");

    internal async Task<OnlineReply> Request(string kind, string? book = null, string? chapter = null, int? count = null)
    {
        if (disposed) return new(false,null,null,"cancelled");
        if (process == null && kind is "hide" or "cancel") return new(true,null,null,null);
        long id = ++next;
        var result = new TaskCompletionSource<OnlineReply>(TaskCreationOptions.RunContinuationsAsynchronously);
        try {
            if (process == null) Start();
            pending.Add(id,result);
            process!.StandardInput.WriteLine(JsonSerializer.Serialize(new {id,kind,book,chapter,count}));
            return await result.Task;
        } catch (Exception e) when (e is IOException or Win32Exception or InvalidOperationException) {
            return new(false,null,null,e is Win32Exception ? "node-missing" : "service-failed");
        } finally { pending.Remove(id); }
    }
    void Start()
    {
        var info = new ProcessStartInfo("node.exe") {
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true, RedirectStandardOutput=true,
            StandardInputEncoding=new UTF8Encoding(false), StandardOutputEncoding=Encoding.UTF8
        };
        info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory,"online","main.cjs"));
        info.ArgumentList.Add(storage); info.ArgumentList.Add(NovelLibrary.DefaultCache);
        var child = new Process { StartInfo=info };
        child.OutputDataReceived += (_,msg) => {
            if (!dispatcher.HasShutdownStarted) dispatcher.BeginInvoke(new Action(() => Receive(child,msg.Data)));
        };
        try { child.Start(); process = child; child.BeginOutputReadLine(); }
        catch { child.Dispose(); process = null; throw; }
    }
    void Receive(Process child, string? line)
    {
        if (process != child) return;
        if (line == null) {
            process = null; child.Dispose();
            foreach (var item in pending.Values) item.TrySetResult(new(false,null,null,"service-failed"));
            return;
        }
        try {
            using var doc = JsonDocument.Parse(line);
            var value = doc.RootElement;
            string? Field(string name) => value.TryGetProperty(name,out var v) ? v.GetString() : null;
            if (Field("status") is {} status) { Status?.Invoke(status); return; }
            if (value.TryGetProperty("id",out var key) && pending.TryGetValue(key.GetInt64(),out var result))
                result.TrySetResult(new(value.GetProperty("ok").GetBoolean(),Field("chapter"),Field("skipped"),Field("reason")));
        } catch (JsonException) { }
    }
    public void Dispose()
    {
        disposed = true;
        if (process != null) {
            try { process.StandardInput.Close(); } catch (IOException) { }
            process.Dispose(); process = null;
        }
        foreach (var item in pending.Values) item.TrySetResult(new(false,null,null,"cancelled"));
    }
    internal static string Message(string? reason) => reason switch {
        "waiting-login" => "请在专用 Edge 登录起点，完成后会自动继续。",
        "loading" => "正在获取在线内容…",
        "node-missing" => "找不到 Node.js，请安装 Node.js 22 或更高版本后重启阅读条。",
        "access-blocked" => "起点访问受阻，已停止。可显示浏览器检查。",
        "needs-login" or "login-failed" => "需要重新登录，请刷新在线书架。",
        "locked" => "当前账号无法阅读此章。",
        "connection-failed" => "伴随扩展未连接，请打开「浏览器连接设置」。",
        "timeout" => "等待起点页面超时，可显示浏览器检查。",
        "cancelled" => "任务已取消。",
        "hide-failed" or "show-failed" or "browser-failed" => "无法控制专用 Edge，请检查浏览器。",
        "cache-error" => "本地缓存写入失败。",
        "unknown-chapter" => "目录中找不到此章，请刷新目录。",
        "page-error" or "unsupported-content" or "content-not-found" => "未能读取可用正文，可显示浏览器检查。",
        _ => "在线服务失败，请检查 Node.js、专用 Edge 和本机存储。"
    };
}
