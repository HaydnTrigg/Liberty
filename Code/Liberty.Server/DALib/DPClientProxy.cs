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

    public virtual void OnConnect(int result)
    {
    }

    public virtual void OnDisconnect()
    {
    }

    public bool Send(ReadOnlySpan<byte> data) => Server!.SendTo(this, data);

    public bool Disconnect()
    {
        Server!.DisconnectClient(this);
        return true;
    }

    public bool GetConnectionStats(out ConnectionStats stats) => Server!.GetConnectionStats(this, out stats);

    public double GetLinkSaturation() => Server!.GetLinkSaturation(this);

    public uint GetSendQSize() => GetConnectionStats(out ConnectionStats stats) ? (uint)stats.QueuedMessages : 0;

    public uint GetSendQBytes() => GetConnectionStats(out ConnectionStats stats) ? (uint)stats.QueuedBytes : 0;

    public void Delete() => Destruct();

    protected virtual void Destruct()
    {
    }
}
