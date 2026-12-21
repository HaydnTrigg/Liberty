using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Liberty.Network;

public sealed class ListServerClient : IDisposable
{
    private const int RequestTimeout = 10;

    private readonly HttpClient _http;

    private ListServerClient(string host, int port, AddressFamily family)
    {
        Address = NetworkAddress.Join(host, port);
        Family = family;
        SocketsHttpHandler handler = new();
        if (family != AddressFamily.Unspecified)
        {
            handler.ConnectCallback = (context, cancellation) => ConnectAsync(context.DnsEndPoint, family, cancellation);
        }
        _http = new HttpClient(handler)
        {
            BaseAddress = new Uri($"http://{Address}"),
            Timeout = TimeSpan.FromSeconds(RequestTimeout),
        };
    }

    public string Address { get; }

    public AddressFamily Family { get; }

    public static ListServerClient? Create(string address, AddressFamily family = AddressFamily.Unspecified) =>
        NetworkAddress.TrySplit(address, out string host, out int port) ? Create(host, port == 0 ? Protocol.ListServerPort : port, family) : null;

    public static ListServerClient? Create(string host, int port, AddressFamily family = AddressFamily.Unspecified) =>
        port is > 0 and <= ushort.MaxValue && Uri.CheckHostName(host) != UriHostNameType.Unknown ? new ListServerClient(host, port, family) : null;

    public static bool IsFailure(Exception exception) =>
        exception is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException;

    public async Task AnnounceAsync(ListedServer server, CancellationToken cancellation)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync(Protocol.ListServerPath, server, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    public async Task WithdrawAsync(Guid server, CancellationToken cancellation)
    {
        using HttpResponseMessage response = await _http.DeleteAsync($"{Protocol.ListServerPath}/{server}", cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    public async Task<ListedServer[]> FetchAsync(CancellationToken cancellation) =>
        await _http.GetFromJsonAsync<ListedServer[]>(Protocol.ListServerPath, cancellation).ConfigureAwait(false) ?? [];

    public void Dispose() => _http.Dispose();

    private static async ValueTask<Stream> ConnectAsync(DnsEndPoint endPoint, AddressFamily family, CancellationToken cancellation)
    {
        IPAddress[] addresses = IPAddress.TryParse(endPoint.Host, out IPAddress? literal)
            ? [NetworkAddress.Normalize(literal)]
            : await Dns.GetHostAddressesAsync(endPoint.Host, family, cancellation).ConfigureAwait(false);
        addresses = Array.FindAll(addresses, address => address.AddressFamily == family);
        if (addresses.Length == 0)
        {
            throw new HttpRequestException($"{endPoint.Host} has no {(family == AddressFamily.InterNetworkV6 ? "IPv6" : "IPv4")} address");
        }
        Socket socket = new(family, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, endPoint.Port, cancellation).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
