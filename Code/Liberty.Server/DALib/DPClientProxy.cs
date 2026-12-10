using System;
using Liberty.Network;

namespace Liberty.Server;

public class DPClientProxy
{
    public DPServer? Server { get; set; }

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

    public bool GetConnectionStats(out ConnectionStats stats) => Server!.GetConnectionStats(this, out stats);

    public double GetLinkSaturation() => Server!.GetLinkSaturation(this);

    public void Delete() => Destruct();

    protected virtual void Destruct()
    {
    }
}
