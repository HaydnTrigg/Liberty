namespace Liberty.Server;

public class RemoteClientConnection : ClientConnection
{
    public uint ClientId = 0;

    protected override void Destruct()
    {
        if (RemoteClient.Instance.GetClient(ClientId) == this)
        {
            RemoteClient.Instance.RemoveClient(ClientId);
        }
        base.Destruct();
    }

    public override void OnReceive(byte[]? data, uint size)
    {
        if (data == null)
        {
            return;
        }

        int offset = 0;
        int remaining = (int)size;

        while (remaining > 0)
        {
            if (remaining < 2)
            {
                Disconnect();
                return;
            }

            ushort typeWord = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(global::System.MemoryExtensions.AsSpan(data, offset));
            offset += sizeof(ushort);
            remaining -= sizeof(ushort);

            uint read = 0;
            Packet? packet = RemoteClient.Instance.Factory!.CreatePacket((uint)(typeWord >> 8), (uint)(typeWord & 0xFF));

            if (packet == null || packet.Deserialize(global::System.MemoryExtensions.AsMemory(data, offset), (uint)remaining, ref read) != PacketResult.Ok)
            {
                Disconnect();
                return;
            }

            RemoteClient.Instance.HandlePacket(ClientId, packet);
            offset += (int)read;
            remaining -= (int)read;
        }
    }

    public override void OnConnect()
    {
        if (ClientId == 0)
        {
            ClientId = RemoteClient.Instance.AddClient(this);
        }

        RemoteClient.Instance.OnConnect(ClientId);
    }

    public override void OnDisconnect()
    {
        if (RemoteClient.Instance.GetClient(ClientId) == this)
        {
            RemoteClient.Instance.DropClient(ClientId);
        }
    }
}
