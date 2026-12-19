using System;

namespace Liberty.Network;

public interface IConnectionHandler
{
    static IConnectionHandler None { get; } = new Ignored();

    void Received(Memory<byte> message);

    void Disconnected();

    private sealed class Ignored : IConnectionHandler
    {
        public void Received(Memory<byte> message)
        {
        }

        public void Disconnected()
        {
        }
    }
}

public interface IClientHandler : IConnectionHandler
{
    void Connected(ConnectResult result);
}
