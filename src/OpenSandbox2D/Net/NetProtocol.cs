namespace OpenSandbox2D.Net;

/// <summary>Fixed numbers of the LAN protocol. Bump <see cref="Version"/> whenever a message layout changes.</summary>
public static class NetProtocol
{
    public const int Version = 11;

    /// <summary>TCP game channel (host listens).</summary>
    public const int GamePort = 47611;

    /// <summary>UDP discovery beacons (host broadcasts, browsers listen).</summary>
    public const int DiscoveryPort = 47612;

    /// <summary>Host plus three guests (docs/concept.md 7.8).</summary>
    public const int MaxPlayers = 4;

    /// <summary>The host is always network player 0; guests get 1..3.</summary>
    public const int HostNetId = 0;

    /// <summary>
    /// Every machine simulates its own player as id 0. Other players get simulation ids
    /// <c>RemoteSimIdBase + netId</c>, so bullet owners and NPC targets never collide with the local id.
    /// </summary>
    public const int RemoteSimIdBase = 100;

    public const float PlayerStateInterval = 1f / 20f;
    public const float NpcSnapshotInterval = 1f / 10f;
    public const float ClockInterval = 1f;
    public const float WantedInterval = 1f / 5f;
    public const float BeaconInterval = 1f;

    /// <summary>A beacon not heard again within this time drops off the browser list.</summary>
    public const float BeaconTimeout = 3.5f;

    /// <summary>Largest frame either side accepts; anything bigger is a broken or hostile peer.</summary>
    public const int MaxFrameBytes = 256 * 1024;

    public static int SimIdFor(int netId) => RemoteSimIdBase + netId;

    public static bool IsRemoteSimId(int simId) => simId >= RemoteSimIdBase;

    public static string PlayerLabel(int netId) => netId == HostNetId ? "Host" : $"Player {netId + 1}";
}
