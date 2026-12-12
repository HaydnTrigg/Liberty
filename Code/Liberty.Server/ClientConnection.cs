using System;
using Liberty.Network;

namespace Liberty.Server;

public class ClientConnection
{
    public SessionHost? Server { get; set; }

    public uint Connection { get; set; }

    public virtual void OnReceive(byte[]? data, uint size)
    {
    }

    public virtual void OnConnect()
    {
    }

    public virtual void OnDisconnect()
    {
    }

    public void Send(ReadOnlySpan<byte> data) => Server!.SendTo(this, data);

    public void Disconnect()
    {
        Server!.DisconnectClient(this);
    }

    public bool GetConnectionStatistics(out ConnectionStatistics statistics) => Server!.GetConnectionStatistics(this, out statistics);

    public double GetLinkSaturation() => Server!.GetLinkSaturation(this);

    public void Delete() => Destruct();

    protected virtual void Destruct()
    {
    }
}
