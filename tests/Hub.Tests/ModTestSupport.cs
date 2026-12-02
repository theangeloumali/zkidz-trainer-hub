using System.IO.Compression;
using System.Net;
using System.Text;

namespace Hub.Tests;

static class ModTestSupport
{
    public static string Zip(params (string Name, string Text)[] entries)
    {
        string path = Path.Combine(TempFolder.Create(), "package.zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, text) in entries)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(text);
        }
        return path;
    }

    public static byte[] Bytes(params (string Name, string Text)[] entries) => File.ReadAllBytes(Zip(entries));

    /// <summary>Every file under a folder with its text, so two states can be compared.</summary>
    public static string Snapshot(string folder) => string.Join("\n", Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories)
        .Select(path => Path.GetRelativePath(folder, path) + (File.Exists(path) ? "=" + File.ReadAllText(path) : "/"))
        .Order());

    public static string Sha256(byte[] bytes) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
}

/// <summary>Serves fixed responses by URL, so release lookups and downloads run without a network.</summary>
sealed class FakeHttp(Dictionary<string, byte[]> responses) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(responses.TryGetValue(request.RequestUri!.ToString(), out var body)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
            : new HttpResponseMessage(HttpStatusCode.NotFound));

    public static byte[] Json(string text) => Encoding.UTF8.GetBytes(text);
}
