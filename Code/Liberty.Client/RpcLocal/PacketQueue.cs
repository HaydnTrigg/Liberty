using System.Collections.Generic;

namespace Liberty.Client.RpcLocal;

public class PacketQueue
{
    private readonly Queue<Packet> _toServer = new();
    private readonly Queue<Packet> _toClient = new();

    public void PushToClient(Packet packet) => _toClient.Enqueue(packet);

    public void PushToServer(Packet packet) => _toServer.Enqueue(packet);

    public Packet? PopForClient() => Pop(_toClient);

    public Packet? PopForServer() => Pop(_toServer);

    private static Packet? Pop(Queue<Packet> queue) => queue.TryDequeue(out Packet? packet) ? packet : null;
}
