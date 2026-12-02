using System.Security.Cryptography;
using System.Text.Json;

namespace Hub.Core.Mods;

/// <summary>A GitHub release asset whose name starts with NamePrefix; Tag null means the latest release.</summary>
public sealed record AssetSource(string Owner, string Repo, string? Tag, string NamePrefix, string? PinnedSha256 = null);

public sealed record ReleaseAsset(string Name, string Url, string Sha256);

/// <summary>Finds release assets and downloads them, refusing any whose sha256 is unknown or differs.</summary>
public sealed class ReleaseClient
{
    const string DigestPrefix = "sha256:";
    readonly HttpClient http;

    public ReleaseClient(HttpClient http)
    {
        this.http = http;
        // GitHub's API rejects requests without a User-Agent
        if (http.DefaultRequestHeaders.UserAgent.Count == 0) http.DefaultRequestHeaders.UserAgent.ParseAdd("ZKidz-Trainer-Hub");
    }

    public async Task<string> LatestTag(string owner, string repo)
    {
        using var json = await Release(owner, repo, null);
        return json.RootElement.GetProperty("tag_name").GetString() ?? "";
    }

    public async Task<ReleaseAsset> FindAsset(AssetSource source)
    {
        using var json = await Release(source.Owner, source.Repo, source.Tag);
        foreach (var asset in json.RootElement.GetProperty("assets").EnumerateArray())
        {
            string name = asset.GetProperty("name").GetString() ?? "";
            if (!name.StartsWith(source.NamePrefix, StringComparison.Ordinal)) continue;
            string? digest = asset.TryGetProperty("digest", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
            string? published = digest is not null && digest.StartsWith(DigestPrefix, StringComparison.Ordinal) ? digest[DigestPrefix.Length..].ToLowerInvariant() : null;
            if (source.PinnedSha256 is { } pin && published is not null && published != pin)
                throw new InvalidDataException($"{name}: the published digest differs from the pinned one");
            string sha256 = source.PinnedSha256 ?? published ?? throw new InvalidDataException($"{name} has no sha256 digest, so it cannot be verified");
            return new ReleaseAsset(name, asset.GetProperty("browser_download_url").GetString() ?? "", sha256);
        }
        throw new ModInstallException($"No download starting with {source.NamePrefix} in {source.Owner}/{source.Repo}");
    }

    async Task<JsonDocument> Release(string owner, string repo, string? tag) => JsonDocument.Parse(
        await http.GetStringAsync($"https://api.github.com/repos/{owner}/{repo}/releases/{(tag is null ? "latest" : "tags/" + tag)}"));

    /// <summary>The verified bytes stay in memory: a copy on disk could be swapped between the check and its use.</summary>
    public async Task<byte[]> Download(ReleaseAsset asset)
    {
        byte[] bytes = await http.GetByteArrayAsync(asset.Url);
        if (Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() != asset.Sha256)
            throw new InvalidDataException($"{asset.Name} does not match its sha256 digest, so it was not used");
        return bytes;
    }
}
