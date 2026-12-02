namespace Hub.Core;

public static class UpdateCheck
{
    public const string Owner = "theangeloumali", Repo = "zkidz-trainer-hub";

    /// <summary>True when a release tag such as v1.0.1 is newer than the running version.</summary>
    public static bool IsNewer(string tag, Version current) =>
        Version.TryParse(tag.TrimStart('v', 'V'), out var latest)
        && latest > new Version(current.Major, current.Minor, Math.Max(current.Build, 0));
}
