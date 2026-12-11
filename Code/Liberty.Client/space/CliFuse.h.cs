
using System.Collections.Generic;
namespace Liberty.Client;

public partial class ClientFuse : Fuse
{
    public ClientFuse(in ID_String name, float lifetime = -1.0f) : base(name, lifetime)
    {
    }

    public ClientFuse() : this(new ID_String(""), -1.0f)
    {
    }

    public new ClientFuse Clone()
    {
        return new ClientFuse(this);
    }

    protected ClientFuse(ClientFuse other) : base(other)
    {
    }
}

public partial class ClientFuseDB : FuseDB
{
    protected Dictionary<uint, ClientFuse> fuses = [];
    protected static ClientFuseDB db = new();
}
