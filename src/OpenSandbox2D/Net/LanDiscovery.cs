using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace OpenSandbox2D.Net;

/// <summary>A game heard on the LAN.</summary>
public sealed record LanSessionInfo(string Address, int Port, int Players, int MaxPlayers, int Day, float Hour, bool SameVersion, bool PoliceEnabled = true);

/// <summary>Listens for host beacons while the join screen is open.</summary>
public sealed class LanDiscovery : IDisposable
{
    private readonly UdpClient _udp;
    private readonly CancellationTokenSource _stop = new();
    private readonly Dictionary<string, (LanSessionInfo Info, long SeenAt)> _seen = new();
    private readonly object _lock = new();

    public string? Error { get; }

    public LanDiscovery()
    {
        _udp = new UdpClient(AddressFamily.InterNetwork);
        try
        {
            _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _udp.Client.Bind(new IPEndPoint(IPAddress.Any, NetProtocol.DiscoveryPort));
            _ = Task.Run(ReceiveLoop);
        }
        catch (SocketException ex)
        {
            Error = $"Can't listen for games ({ex.SocketErrorCode}).";
        }
    }

    /// <summary>Games heard in the last few seconds, oldest first so the list doesn't jump.</summary>
    public IReadOnlyList<LanSessionInfo> Sessions
    {
        get
        {
            var now = Stopwatch.GetTimestamp();
            lock (_lock)
            {
                foreach (var key in _seen.Where(kv => Elapsed(kv.Value.SeenAt, now) > NetProtocol.BeaconTimeout)
                             .Select(kv => kv.Key).ToList())
                    _seen.Remove(key);
                return _seen.Values.Select(v => v.Info).OrderBy(i => i.Address, StringComparer.Ordinal).ToList();
            }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _udp.Dispose();
    }

    private static double Elapsed(long from, long to) => (to - from) / (double)Stopwatch.Frequency;

    private async Task ReceiveLoop()
    {
        while (!_stop.IsCancellationRequested)
        {
            UdpReceiveResult res;
            try
            {
                res = await _udp.ReceiveAsync(_stop.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            if (!LanBeacon.TryParse(res.Buffer, out var b))
                continue;
            var address = res.RemoteEndPoint.Address.ToString();
            var info = new LanSessionInfo(address, b.GamePort, b.Players, b.MaxPlayers, b.Day, b.Hour,
                b.Version == NetProtocol.Version, b.PoliceEnabled);
            lock (_lock)
            {
                // The loopback copy and the broadcast copy of one beacon are the same game: keep the LAN address.
                var key = $"{b.GamePort}:{(IPAddress.IsLoopback(res.RemoteEndPoint.Address) ? "local" : address)}";
                if (IPAddress.IsLoopback(res.RemoteEndPoint.Address) &&
                    _seen.Keys.Any(k => k.StartsWith($"{b.GamePort}:", StringComparison.Ordinal) && k != key))
                    continue;
                _seen[key] = (info, Stopwatch.GetTimestamp());
            }
        }
    }
}
