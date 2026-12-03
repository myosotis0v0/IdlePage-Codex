using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal sealed record Book(string Id, string Title);
internal sealed record Chapter(string Id, string Title, string Volume);
internal sealed record Bookmark(string ChapterId, string Title, int Offset, int Percent);

internal sealed class NovelLibrary(string cache, string? fallback = null)
{
    internal static readonly Book Sample = new("sample", "桥上的旧车票（样例）");
    internal static readonly string[] Paragraphs = [
        "巷口的钟慢了两分钟。每天下班，她都能赶在最后一声钟响前走到桥上。",
        "今天桥上多了一把蓝伞，伞下压着一张旧车票。她认得背面那个歪歪扭扭的站名。",
        "河面上传来船铃。她把票翻过来，发车时间正好是两分钟以后。",
        "再抬头时，那座拆了十年的小站亮起了一盏灯。"
    ];
    internal static readonly Chapter[] SampleCatalog = [
        new("bridge", "桥上的蓝伞", "旧车票"), new("station", "小站的灯", "旧车票")
    ];
    internal static string DefaultCache => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Code", "User", "globalStorage", "myosotis0v0.idle-page", "reading-cache");

    T? Read<T>(string key, string kind, Func<JsonElement,T> parse) where T : class
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key))) + ".json";
        return ReadFile(cache,hash,key,kind,parse) ?? (fallback == null ? null : ReadFile(fallback,hash,key,kind,parse));
    }

    static T? ReadFile<T>(string directory, string hash, string key, string kind, Func<JsonElement,T> parse) where T : class
    {
        try {
            using var file = new FileStream(Path.Combine(directory, hash), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (file.Length > 10 * 1024 * 1024) return null;
            using var doc = JsonDocument.Parse(file);
            var root = doc.RootElement;
            if (root.GetProperty("version").GetInt32() != 1 || root.GetProperty("key").GetString() != key ||
                root.GetProperty("kind").GetString() != kind) return null;
            return parse(root.GetProperty("value"));
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or
            InvalidOperationException or KeyNotFoundException or FormatException) { return null; }
    }

    Book[]? CachedBooks() => Read("shelf:qidian", "shelf", value => value.GetProperty("books").EnumerateArray()
        .Select(row => new Book(Field(row, "id"), Field(row, "title"))).ToArray());
    internal Book[] Books() => [..CachedBooks() ?? [], Sample];
    internal bool HasShelf => CachedBooks() != null;
    internal Chapter[] Catalog(string book) => book == Sample.Id ? SampleCatalog :
        Read("catalog:" + book, "catalog", value => value.GetProperty("catalog").GetProperty("chapters").EnumerateArray()
            .Select(row => new Chapter(Field(row, "id"), Field(row, "title"), Field(row, "volume"))).ToArray()) ?? [];
    internal string? Content(string book, string chapter)
    {
        if (book == Sample.Id) return chapter switch {
            "bridge" => string.Join('\n', Paragraphs[..2]), "station" => string.Join('\n', Paragraphs[2..]), _ => null };
        return Read($"chapter:{book}:{chapter}", "chapter", value => Field(value, "text"))?.ReplaceLineEndings("\n");
    }
    static string Field(JsonElement value, string name) => value.GetProperty(name).GetString() ?? throw new JsonException();
}

internal sealed record ReadingState(string? LastBook, Dictionary<string, Bookmark> Books)
{
    internal static ReadingState Load(string path)
    {
        try {
            var saved = JsonSerializer.Deserialize<ReadingState>(File.ReadAllText(path));
            if (saved?.Books != null) return saved;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        return new(null, []);
    }
    internal static void Write<T>(string path, T value)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, true);
    }
}
