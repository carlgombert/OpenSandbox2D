using System.Collections.Concurrent;
using System.Net.Sockets;

namespace OpenSandbox2D.Net;

/// <summary>
/// One reliable TCP link. A background thread reads frames and decodes them into <see cref="Incoming"/>;
/// the game thread drains that queue and calls <see cref="Send"/>. Any socket or decode error closes the link.
/// </summary>
public sealed class NetConnection : IDisposable
{
    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly object _sendLock = new();
    private readonly Thread _reader;
    private volatile bool _closed;

    public ConcurrentQueue<NetMessage> Incoming { get; } = new();
    public bool IsClosed => _closed;
    public string? CloseReason { get; private set; }
    public string RemoteAddress { get; }

    public NetConnection(TcpClient client)
    {
        _client = client;
        _client.NoDelay = true;
        _client.SendTimeout = 2000;
        _stream = client.GetStream();
        RemoteAddress = client.Client.RemoteEndPoint?.ToString() ?? "?";
        _reader = new Thread(ReadLoop) { IsBackground = true, Name = $"net-read {RemoteAddress}" };
        _reader.Start();
    }

    public void Send(NetMessage message)
    {
        if (_closed)
            return;
        var frame = FrameBuffer.Wrap(NetCodec.Encode(message));
        try
        {
            lock (_sendLock)
                _stream.Write(frame, 0, frame.Length);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            Close(ex.Message);
        }
    }

    public void Close(string reason = "closed")
    {
        if (_closed)
            return;
        CloseReason ??= reason;
        _closed = true;
        try
        {
            _client.Close();
        }
        catch (Exception)
        {
            // already gone
        }
    }

    public void Dispose() => Close();

    private void ReadLoop()
    {
        var frames = new FrameBuffer();
        var buf = new byte[16 * 1024];
        try
        {
            while (!_closed)
            {
                var n = _stream.Read(buf, 0, buf.Length);
                if (n <= 0)
                {
                    Close("peer disconnected");
                    return;
                }

                foreach (var frame in frames.Push(buf.AsSpan(0, n)))
                    Incoming.Enqueue(NetCodec.Decode(frame));
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or InvalidDataException)
        {
            Close(ex is InvalidDataException ? $"bad data: {ex.Message}" : "connection lost");
        }
    }
}
