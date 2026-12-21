using System;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Liberty.Network;
using Liberty.Platform;

namespace Liberty.Server;

internal sealed class ListServerAnnouncer : IDisposable
{
    private const int WithdrawTimeout = 2000;

    private readonly ListServerClient[] _clients;
    private readonly Func<ListedServer> _listing;
    private readonly Guid _secret = Guid.NewGuid();
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _announcing;

    private ListServerAnnouncer(ListServerClient[] clients, Func<ListedServer> listing)
    {
        _clients = clients;
        _listing = listing;
        _announcing = Task.WhenAll(clients.Select(AnnounceAsync));
    }

    public static ListServerAnnouncer? Start(string host, int port, Func<ListedServer> listing)
    {
        ListServerClient? ipv4 = ListServerClient.Create(host, port, AddressFamily.InterNetwork);
        ListServerClient? ipv6 = ListServerClient.Create(host, port, AddressFamily.InterNetworkV6);
        if (ipv4 == null || ipv6 == null)
        {
            ipv4?.Dispose();
            ipv6?.Dispose();
            return null;
        }
        return new ListServerAnnouncer([ipv4, ipv6], listing);
    }

    public void Dispose()
    {
        _stop.Cancel();
        _announcing.Wait();
        try
        {
            Task.WhenAll(_clients.Select(client => client.WithdrawAsync(_secret, CancellationToken.None))).Wait(WithdrawTimeout);
        }
        catch (AggregateException exception) when (exception.InnerExceptions.All(ListServerClient.IsFailure))
        {
        }
        foreach (ListServerClient client in _clients)
        {
            client.Dispose();
        }
        _stop.Dispose();
    }

    private async Task AnnounceAsync(ListServerClient client)
    {
        string family = client.Family == AddressFamily.InterNetworkV6 ? "IPv6" : "IPv4";
        bool? listed = null;
        using PeriodicTimer timer = new(TimeSpan.FromSeconds(Protocol.ListServerAnnounceInterval));
        try
        {
            do
            {
                try
                {
                    await client.AnnounceAsync(_listing() with { Guid = _secret }, _stop.Token).ConfigureAwait(false);
                    if (listed != true)
                    {
                        Log.Notice($"Listed over {family} on the list server {client.Address}.");
                    }
                    listed = true;
                }
                catch (Exception exception) when (ListServerClient.IsFailure(exception) && !_stop.IsCancellationRequested)
                {
                    if (listed != false)
                    {
                        Log.Warning($"Cannot announce the server over {family} to the list server {client.Address}: {exception.Message}");
                    }
                    listed = false;
                }
            }
            while (await timer.WaitForNextTickAsync(_stop.Token).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
        }
    }
}
