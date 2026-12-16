using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace OpenSandbox2D.Net;

/// <summary>What happened on the host's side of the wire since the last poll.</summary>
public abstract record HostEvent;

/// <summary>A guest said hello and got a seat. The game sends the welcome.</summary>
public sealed record GuestJoined(int NetId, NetLook Look) : HostEvent;

public sealed record GuestLeft(int NetId, string Reason) : HostEvent;

public sealed record GuestMessage(int NetId, NetMessage Message) : HostEvent;

/// <summary>
/// Listen server: accepts guests on <see cref="NetProtocol.GamePort"/>, seats them (net ids 1..3), relays
/// and broadcasts, and shouts discovery beacons. The game thread calls <see cref="Poll"/> once a frame.
/// </summary>
public sealed class NetHost : IDisposable
{
    private readonly TcpListener _listener;
    private readonly ConcurrentQueue<TcpClient> _accepted = new();
    private readonly List<NetConnection> _pending = new();
    private readonly Dictionary<int, NetConnection> _guests = new();
    private readonly UdpClient _beacon;
    private readonly IPEndPoint[] _beaconTargets =
    {
        new(IPAddress.Broadcast, NetProtocol.DiscoveryPort),
        new(IPAddress.Loopback, NetProtocol.DiscoveryPort)   // a second window on the same machine
    };
    private readonly CancellationTokenSource _stop = new();
    private float _beaconTimer;

    public int Port { get; }
    public int PlayerCount => 1 + _guests.Count;
    public IEnumerable<int> GuestIds => _guests.Keys;

    private NetHost(TcpListener listener, int port)
    {
        _listener = listener;
        Port = port;
        _beacon = new UdpClient { EnableBroadcast = true };
        _ = Task.Run(AcceptLoop);
    }

    /// <summary>Starts listening (port 0 picks a free one). Throws <see cref="SocketException"/> if the port is taken.</summary>
    public static NetHost Start(int port = NetProtocol.GamePort)
    {
        var listener = new TcpListener(IPAddress.Any, port);
        listener.Start();
        return new NetHost(listener, ((IPEndPoint)listener.LocalEndpoint).Port);
    }

    /// <summary>Best guess at the address guests should type if broadcasts are blocked.</summary>
    public static string LocalAddressHint()
    {
        try
        {
            using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            s.Connect("10.255.255.255", 1);   // no packet is sent; this just picks the LAN interface
            return (s.LocalEndPoint as IPEndPoint)?.Address.ToString() ?? "127.0.0.1";
        }
        catch (SocketException)
        {
            return "127.0.0.1";
        }
    }

    public List<HostEvent> Poll()
    {
        var events = new List<HostEvent>();
        while (_accepted.TryDequeue(out var tcp))
            _pending.Add(new NetConnection(tcp));

        for (var i = _pending.Count - 1; i >= 0; i--)
        {
            var conn = _pending[i];
            if (conn.IsClosed)
            {
                _pending.RemoveAt(i);
                continue;
            }

            if (!conn.Incoming.TryDequeue(out var first))
                continue;
            _pending.RemoveAt(i);
            if (first is not HelloMessage hello)
            {
                conn.Close("expected hello");
                continue;
            }

            if (hello.Version != NetProtocol.Version)
            {
                Refuse(conn, "That game is a different version.");
                continue;
            }

            if (FreeSeat() is not { } seat)
            {
                Refuse(conn, "That game is full.");
                continue;
            }

            _guests[seat] = conn;
            events.Add(new GuestJoined(seat, hello.Look));
        }

        foreach (var (id, conn) in _guests.ToList())
        {
            while (conn.Incoming.TryDequeue(out var msg))
                events.Add(new GuestMessage(id, msg));
            if (conn.IsClosed)
            {
                _guests.Remove(id);
                events.Add(new GuestLeft(id, conn.CloseReason ?? "left"));
            }
        }

        return events;
    }

    public void Send(int netId, NetMessage message)
    {
        if (_guests.TryGetValue(netId, out var conn))
            conn.Send(message);
    }

    public void Broadcast(NetMessage message, int exceptNetId = -1)
    {
        foreach (var (id, conn) in _guests)
        {
            if (id != exceptNetId)
                conn.Send(message);
        }
    }

    public void TickBeacon(float dt, int day, float hour, bool policeEnabled = true)
    {
        _beaconTimer -= dt;
        if (_beaconTimer > 0f)
            return;
        _beaconTimer = NetProtocol.BeaconInterval;
        var bytes = new LanBeacon(NetProtocol.Version, Port, PlayerCount, NetProtocol.MaxPlayers, day, hour, policeEnabled).Encode();
        foreach (var target in _beaconTargets)
        {
            try
            {
                _beacon.Send(bytes, bytes.Length, target);
            }
            catch (SocketException)
            {
                // no broadcast route (offline laptop): guests can still join by address
            }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        try
        {
            _listener.Stop();
        }
        catch (SocketException)
        {
        }

        foreach (var c in _pending)
            c.Close("host stopped");
        foreach (var c in _guests.Values)
            c.Close("host stopped");
        _pending.Clear();
        _guests.Clear();
        _beacon.Dispose();
        while (_accepted.TryDequeue(out var tcp))
            tcp.Dispose();
    }

    private int? FreeSeat()
    {
        for (var id = 1; id < NetProtocol.MaxPlayers; id++)
        {
            if (!_guests.ContainsKey(id))
                return id;
        }

        return null;
    }

    private static void Refuse(NetConnection conn, string reason)
    {
        conn.Send(new RejectMessage(reason));
        conn.Close(reason);
    }

    private async Task AcceptLoop()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                var tcp = await _listener.AcceptTcpClientAsync(_stop.Token).ConfigureAwait(false);
                _accepted.Enqueue(tcp);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }
        }
    }
}
