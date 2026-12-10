
namespace Liberty.Client;

public class DPClient
{
    protected global::Liberty.Network.ClientSession? m_hClient;

    protected bool m_bConnected;

    protected global::System.Guid m_guidApplication;

    protected static uint m_dwSourcePort = 0;

    protected static DPClient? last = null;

    public DPClient()
    {
        last = this;

        m_bConnected = false;
        m_guidApplication = DALib.ApplicationGuid;
        m_hClient = new global::Liberty.Network.ClientSession(m_guidApplication.ToByteArray());
    }

    protected virtual void Destruct()
    {
        if (last == this)
        {
            last = null;
        }

        Cleanup();
    }

    public void Delete() => Destruct();

    public void DispatchMsgs()
    {
        while (m_hClient != null && m_hClient.Poll() is global::Liberty.Network.NetworkEvent networkEvent)
        {
            switch (networkEvent.Type)
            {
                case global::Liberty.Network.NetworkEventType.Receive:
                    OnReceive(networkEvent.Data, (uint)(networkEvent.Data?.Length ?? 0));
                    break;

                case global::Liberty.Network.NetworkEventType.Connected:
                    m_bConnected = networkEvent.Result == global::Liberty.Network.ConnectResult.Ok;
                    OnConnect((int)networkEvent.Result);
                    break;

                case global::Liberty.Network.NetworkEventType.Disconnected:
                    OnDisconnect();
                    m_bConnected = false;
                    break;

                case global::Liberty.Network.NetworkEventType.HostFound:
                    OnAddHost(networkEvent.Host!);
                    break;
            }
        }
    }

    public void Cleanup()
    {
        if (m_hClient != null)
        {
            m_hClient.Dispose();
            m_hClient = null;
        }

        m_bConnected = false;
    }

    public bool Connect(string host, ushort[] ports, int portCount, string? password)
    {
        if (m_bConnected || m_hClient == null)
        {
            return false;
        }

        return m_hClient.Connect(host, portCount > 0 ? ports[..portCount] : [], password ?? "", (ushort)m_dwSourcePort);
    }

    public bool Send(global::System.ReadOnlySpan<byte> data)
    {
        return m_bConnected && m_hClient!.Send(data.ToArray());
    }

    public void SetGUID(global::System.Guid guid)
    {
        if (m_hClient != null && guid != m_guidApplication)
        {
            m_hClient.Dispose();
            m_bConnected = false;
            m_hClient = new global::Liberty.Network.ClientSession(guid.ToByteArray());
        }

        m_guidApplication = guid;
    }

    public bool EnumerateHosts()
    {
        return m_hClient != null && m_hClient.EnumerateLan();
    }

    public bool IsEnumeratingHosts()
    {
        return m_hClient != null && m_hClient.IsEnumeratingLan;
    }

    public bool EnumerateHost(string host, ushort port, uint count)
    {
        return m_hClient != null && m_hClient.EnumerateHost(host, port, count);
    }

    public void CancelEnums()
    {
        if (m_hClient != null)
        {
            m_hClient.CancelEnumerations();
        }
    }

    public static uint GetPingDelay()
    {
        return last != null && last.m_hClient != null ? last.m_hClient.PingDelay : 0;
    }

    public static void SetSourcePort(uint port)
    {
        m_dwSourcePort = port;
    }

    public virtual void OnReceive(byte[]? data, uint size)
    {
    }

    public virtual void OnConnect(int result)
    {
    }

    public virtual void OnDisconnect()
    {
    }

    public virtual void OnAddHost(global::Liberty.Network.HostAnswer host)
    {
    }
}
