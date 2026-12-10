
namespace Liberty.Client;

public partial class ClientFuse : Fuse
{
    public ClientFuse(in ID_String name, float lifetime = -1.0f) : base(name, lifetime)
    {
        owner = null;
    }

    public ClientFuse() : this(new ID_String(""), -1.0f)
    {
    }

    public EquippedObj? owner;

    public new ClientFuse Clone()
    {
        return new ClientFuse(this);
    }

    protected ClientFuse(ClientFuse other) : base(other)
    {
        owner = other.owner;
    }

    public void CopyFrom(ClientFuse other)
    {
        base.CopyFrom(other);
        owner = other.owner;
    }
}

public partial class ClientFuseDB : FuseDB
{
    protected StdMap<uint, ClientFuse?> fuses = new();
    protected static ClientFuseDB db = new();
}
