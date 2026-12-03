using Hub.Core;

namespace Trainers.Gladius;

internal static class SinglePlayerGuard
{
    /// <summary>
    /// Null when only single-player sockets are open: a bound socket and the HTTP(S) update check.
    /// A lobby or online game adds a listener, the masterserver on :6120 and UDP, and its UDP outlives the lobby.
    /// </summary>
    public static string? RefusalReason(IReadOnlyList<NetworkEndpoint>? endpoints)
    {
        if (endpoints is null)
            return "Couldn't check Gladius's network connections, so cheats stay off.";
        bool online = endpoints.Any(endpoint => !endpoint.IsTcp || endpoint.State == NetworkEndpoint.TcpListen || endpoint.RemotePort is not (0 or 80 or 443));
        return online ? "Gladius has multiplayer connections open, so cheats stay off. Restart Gladius and play single-player." : null;
    }
}
