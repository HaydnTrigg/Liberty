using System;
namespace Liberty.Client.Network;

public class SessionClient
{
    protected global::Liberty.Network.ClientSession? Session;
    protected bool SessionConnected;

    protected global::System.Guid ApplicationId;

    protected static uint SourcePort = 0;

    protected static SessionClient? LastCreated = null;

    public SessionClient()
    {
        LastCreated = this;

        SessionConnected = false;
        ApplicationId = global::Liberty.Network.NetworkApplication.ApplicationId;
        Session = new global::Liberty.Network.ClientSession(ApplicationId.ToByteArray());
    }

    protected virtual void Destruct()
    {
        if (LastCreated == this)
        {
            LastCreated = null;
        }

        Cleanup();
    }

    public void Delete() => Destruct();

    public void DispatchMessages()
    {
        while (Session != null && Session.Poll() is global::Liberty.Network.NetworkEvent networkEvent)
        {
            switch (networkEvent.Type)
            {
                case global::Liberty.Network.NetworkEventType.Receive:
                    OnReceive(networkEvent.Data, (uint)(networkEvent.Data?.Length ?? 0));
                    break;

                case global::Liberty.Network.NetworkEventType.Connected:
                    SessionConnected = networkEvent.Result == global::Liberty.Network.ConnectResult.Ok;
                    OnConnect(networkEvent.Result);
                    break;

                case global::Liberty.Network.NetworkEventType.Disconnected:
                    OnDisconnect();
                    SessionConnected = false;
                    break;

                case global::Liberty.Network.NetworkEventType.HostFound when networkEvent.Host is { } answer:
                    OnAddHost(answer);
                    break;
            }
        }
    }

    public void Cleanup()
    {
        if (Session != null)
        {
            Session.Dispose();
            Session = null;
        }

        SessionConnected = false;
    }

    public void Connect(string host, ushort[] ports, string? password)
    {
        if (SessionConnected || Session == null)
        {
            return;
        }

        Session.Connect(host, ports, password ?? "", (ushort)SourcePort);
    }

    public void Send(global::System.ReadOnlySpan<byte> message)
    {
        if (SessionConnected)
        {
            Require(Session).Send(message.ToArray());
        }
    }

    public void SetGuid(global::System.Guid guid)
    {
        if (Session != null && guid != ApplicationId)
        {
            Session.Dispose();
            SessionConnected = false;
            Session = new global::Liberty.Network.ClientSession(guid.ToByteArray());
        }

        ApplicationId = guid;
    }

    public void EnumerateHosts()
    {
        Session?.EnumerateLan();
    }

    public bool IsEnumeratingHosts()
    {
        return Session != null && Session.IsEnumeratingLan;
    }

    public bool EnumerateHost(string host, ushort port, uint count)
    {
        return Session != null && Session.EnumerateHost(host, port, count);
    }

    public void CancelEnumerations()
    {
        if (Session != null)
        {
            Session.CancelEnumerations();
        }
    }

    public static uint GetPingDelay()
    {
        return LastCreated != null && LastCreated.Session != null ? LastCreated.Session.PingDelay : 0;
    }

    public static void SetSourcePort(uint port)
    {
        SourcePort = port;
    }

    public virtual void OnReceive(byte[]? message, uint size)
    {
    }

    public virtual void OnConnect(global::Liberty.Network.ConnectResult result)
    {
    }

    public virtual void OnDisconnect()
    {
    }

    public virtual void OnAddHost(global::Liberty.Network.HostAnswer host)
    {
    }
}
