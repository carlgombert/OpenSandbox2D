using System.Net.Sockets;

namespace OpenSandbox2D.Net;

public enum ClientStatus
{
    Connecting,
    Connected,
    Failed,
    Closed
}

/// <summary>A guest's link to a host. Connects in the background, then says hello with the player's look.</summary>
public sealed class NetClient : IDisposable
{
    private readonly Task<TcpClient> _connect;
    private readonly NetLook _look;
    private NetConnection? _conn;
    private bool _disposed;

    public string Address { get; }
    public int Port { get; }
    public ClientStatus Status { get; private set; } = ClientStatus.Connecting;
    public string? Error { get; private set; }

    public NetClient(string address, int port, NetLook look)
    {
        Address = address;
        Port = port;
        _look = look;
        _connect = ConnectAsync(address, port);
    }

    /// <summary>Messages from the host since the last poll. Watch <see cref="Status"/> for a drop.</summary>
    public List<NetMessage> Poll()
    {
        var list = new List<NetMessage>();
        if (Status == ClientStatus.Connecting && _connect.IsCompleted)
        {
            if (_connect.IsCompletedSuccessfully)
            {
                _conn = new NetConnection(_connect.Result);
                _conn.Send(new HelloMessage(NetProtocol.Version, _look));
                Status = ClientStatus.Connected;
            }
            else
            {
                Status = ClientStatus.Failed;
                Error = "No game answered at that address.";
            }
        }

        if (_conn is null)
            return list;
        while (_conn.Incoming.TryDequeue(out var msg))
            list.Add(msg);
        if (_conn.IsClosed && Status == ClientStatus.Connected)
        {
            Status = ClientStatus.Closed;
            Error ??= _conn.CloseReason;
        }

        return list;
    }

    public void Send(NetMessage message) => _conn?.Send(message);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _conn?.Close("left");
        if (_connect.IsCompletedSuccessfully && _conn is null)
            _connect.Result.Dispose();
    }

    private static async Task<TcpClient> ConnectAsync(string address, int port)
    {
        var tcp = new TcpClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        try
        {
            await tcp.ConnectAsync(address, port, timeout.Token).ConfigureAwait(false);
            return tcp;
        }
        catch
        {
            tcp.Dispose();
            throw;
        }
    }
}
