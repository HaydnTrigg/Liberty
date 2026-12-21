using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Liberty.Platform;

namespace Liberty.Network;

public sealed class ServerFinder(Guid application) : IDisposable
{
    private const int LanInterval = 1500;
    private const int HostInterval = 1000;
    private const int AnswerWait = 3000;
    private const int ReceiveBufferSize = 4096;

    private readonly ConcurrentQueue<HostAnswer> _found = new();
    private readonly Lock _sync = new();
    private readonly Dictionary<uint, bool> _activeNonces = [];
    private Socket? _socket;
    private CancellationTokenSource _cancellation = new();
    private uint _nextNonce = 1;
    private bool _enumeratingLan;
    private bool _disposed;

    public Guid Application { get; } = application;

    public bool IsEnumeratingLan
    {
        get
        {
            lock (_sync)
            {
                return _enumeratingLan;
            }
        }
    }

    public bool EnumerateLan()
    {
        Socket? udp;
        uint nonce;
        CancellationToken token;
        lock (_sync)
        {
            if (_enumeratingLan)
            {
                return true;
            }
            udp = OpenSocket();
            if (udp == null)
            {
                return false;
            }
            _enumeratingLan = true;
            nonce = _nextNonce++;
            _activeNonces[nonce] = true;
            token = _cancellation.Token;
        }
        _ = BroadcastLoopAsync(udp, nonce, token);
        return true;
    }

    public bool EnumerateHost(string host, ushort port, uint count)
    {
        Socket? udp;
        uint nonce;
        CancellationToken token;
        lock (_sync)
        {
            udp = OpenSocket();
            if (udp == null)
            {
                return false;
            }
            nonce = _nextNonce++;
            _activeNonces[nonce] = false;
            token = _cancellation.Token;
        }
        _ = QueryLoopAsync(udp, host, port, Math.Max(count, 1), nonce, token);
        return true;
    }

    public void Cancel()
    {
        lock (_sync)
        {
            _cancellation.Cancel();
            _cancellation = new CancellationTokenSource();
            _activeNonces.Clear();
            _enumeratingLan = false;
        }
    }

    public void Poll(Action<HostAnswer> found)
    {
        while (_found.TryDequeue(out HostAnswer? answer))
        {
            found(answer);
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _disposed = true;
            _cancellation.Cancel();
            _activeNonces.Clear();
            _enumeratingLan = false;
            _socket?.Dispose();
            _socket = null;
        }
    }

    private static uint Now() => (uint)Environment.TickCount64;

    private Socket? OpenSocket()
    {
        if (_socket != null || _disposed)
        {
            return _socket;
        }
        Socket udp = Discovery.CreateUdpSocket();
        try
        {
            udp.EnableBroadcast = true;
            udp.Bind(new IPEndPoint(NetworkAddress.Any(udp), 0));
        }
        catch (SocketException exception)
        {
            udp.Dispose();
            Log.Warning($"Cannot enumerate servers: {exception.Message}");
            return null;
        }
        _socket = udp;
        _ = Discovery.ReceiveAsync(udp, ReceiveBufferSize, Answered);
        return udp;
    }

    private async Task BroadcastLoopAsync(Socket udp, uint nonce, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                byte[] query = Discovery.WriteQuery(Application, new Query(nonce, Now()));
                foreach (IPAddress address in BroadcastAddresses())
                {
                    await Discovery.SendAsync(udp, query, new IPEndPoint(NetworkAddress.For(udp, address), Protocol.DiscoveryPort)).ConfigureAwait(false);
                }
                foreach (IPAddress group in NetworkAddress.DiscoveryGroups(udp))
                {
                    await Discovery.SendAsync(udp, query, new IPEndPoint(group, Protocol.DiscoveryPort)).ConfigureAwait(false);
                }
                await Task.Delay(LanInterval, token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task QueryLoopAsync(Socket udp, string host, ushort port, uint count, uint nonce, CancellationToken token)
    {
        try
        {
            IPAddress address = await Discovery.ResolveAsync(host, token).ConfigureAwait(false);
            for (uint queryIndex = 0; queryIndex < count; queryIndex++)
            {
                if (queryIndex != 0)
                {
                    await Task.Delay(HostInterval, token).ConfigureAwait(false);
                }
                await Discovery.SendAsync(udp, Discovery.WriteQuery(Application, new Query(nonce, Now())),
                    new IPEndPoint(NetworkAddress.For(udp, address), port)).ConfigureAwait(false);
            }
            await Task.Delay(AnswerWait, token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException)
        {
        }
        lock (_sync)
        {
            _activeNonces.Remove(nonce);
        }
    }

    private static List<IPAddress> BroadcastAddresses()
    {
        List<IPAddress> addresses = [IPAddress.Broadcast];
        foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up)
            {
                continue;
            }
            foreach (UnicastIPAddressInformation unicast in adapter.GetIPProperties().UnicastAddresses)
            {
                if (unicast.Address.AddressFamily != AddressFamily.InterNetwork)
                {
                    continue;
                }
                uint address = BinaryPrimitives.ReadUInt32BigEndian(unicast.Address.GetAddressBytes());
                uint mask = BinaryPrimitives.ReadUInt32BigEndian(unicast.IPv4Mask.GetAddressBytes());
                byte[] broadcast = new byte[4];
                BinaryPrimitives.WriteUInt32BigEndian(broadcast, address | ~mask);
                IPAddress subnet = new(broadcast);
                if (!addresses.Contains(subnet))
                {
                    addresses.Add(subnet);
                }
            }
        }
        return addresses;
    }

    private void Answered(ReadOnlySpan<byte> datagram, EndPoint sender)
    {
        (Query query, HostAnswer host) = Discovery.ReadAnswer(datagram, Application);
        bool fromLan;
        lock (_sync)
        {
            if (query == Query.None || !_activeNonces.TryGetValue(query.Nonce, out fromLan))
            {
                return;
            }
        }
        _found.Enqueue(host with
        {
            Address = NetworkAddress.Normalize(((IPEndPoint)sender).Address).ToString(),
            RoundTrip = Now() - query.Sent,
            IsLan = fromLan,
        });
    }
}
