using Hub.Core.Mods;
using static Hub.Tests.ModTestSupport;

namespace Hub.Tests;

public static class ReleaseClientTests
{
    const string Latest = "https://api.github.com/repos/owner/repo/releases/latest";
    const string Download = "https://github.com/owner/repo/releases/download/v1/pack-v1.zip";
    static readonly byte[] Package = [1, 2, 3, 4];

    static string ReleaseJson(string digest) => "{\"tag_name\":\"v1\",\"assets\":[{\"name\":\"other.txt\",\"browser_download_url\":\"x\",\"digest\":null}," +
        "{\"name\":\"pack-v1.zip\",\"browser_download_url\":\"" + Download + "\",\"digest\":" + digest + "}]}";

    static ReleaseClient Client(string digest) => new(new HttpClient(new FakeHttp(new()
    {
        [Latest] = FakeHttp.Json(ReleaseJson(digest)),
        [Download] = Package,
    })));

    public static void TestFindsTheMatchingAssetAndItsDigest()
    {
        var asset = Client("\"sha256:" + Sha256(Package) + "\"").FindAsset(new AssetSource("owner", "repo", null, "pack-")).Result;
        Check.Equal("pack-v1.zip", asset.Name, "name");
        Check.Equal(Sha256(Package), asset.Sha256, "digest");
    }

    public static void TestAVerifiedDownloadReturnsItsBytes()
    {
        var client = Client("\"sha256:" + Sha256(Package) + "\"");
        byte[] bytes = client.Download(client.FindAsset(new AssetSource("owner", "repo", null, "pack-")).Result).Result;
        Check.Equal(4, bytes.Length, "bytes");
    }

    public static void TestADownloadWhoseHashDiffersIsRefused()
    {
        var client = Client("\"sha256:" + new string('0', 64) + "\"");
        bool refused = false;
        try { client.Download(client.FindAsset(new AssetSource("owner", "repo", null, "pack-")).Result).Wait(); }
        catch (AggregateException error) when (error.InnerException is InvalidDataException) { refused = true; }
        Check.True(refused, "refused");
    }

    public static void TestAPublishedDigestThatDiffersFromThePinIsRefused()
    {
        bool refused = false;
        try { Client("\"sha256:" + Sha256(Package) + "\"").FindAsset(new AssetSource("owner", "repo", null, "pack-", new string('0', 64))).Wait(); }
        catch (AggregateException error) when (error.InnerException is InvalidDataException) { refused = true; }
        Check.True(refused, "refused");
    }

    public static void TestAReleaseWithoutTheAssetSaysWhatIsMissing()
    {
        bool refused = false;
        try { Client("null").FindAsset(new AssetSource("owner", "repo", null, "missing-")).Wait(); }
        catch (AggregateException error) when (error.InnerException is ModInstallException) { refused = true; }
        Check.True(refused, "refused");
    }

    public static void TestAnAssetWithoutADigestIsRefusedUnlessPinned()
    {
        bool refused = false;
        try { Client("null").FindAsset(new AssetSource("owner", "repo", null, "pack-")).Wait(); }
        catch (AggregateException error) when (error.InnerException is InvalidDataException) { refused = true; }
        Check.True(refused, "no digest refused");
        var pinned = Client("null").FindAsset(new AssetSource("owner", "repo", null, "pack-", Sha256(Package))).Result;
        Check.Equal(Sha256(Package), pinned.Sha256, "pin used");
    }
}
