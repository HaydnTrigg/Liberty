
namespace Liberty.Game.Server;

public partial class ServerFuse : Fuse
{

    public ServerFuse(in ID_String name, float lifetime = -1.0f) : base(name, lifetime)
    {
        owner = null;
        destroyRoot = false;
    }

    public ServerFuse() : this(new ID_String(""), -1.0f)
    {
    }

    public new ServerFuse Clone()
    {
        return new ServerFuse(this);
    }

    protected ServerFuse(ServerFuse other) : base(other)
    {
        owner = other.owner;
        destroyRoot = other.destroyRoot;
    }

    public bool DestroysRoot()
    {
        return destroyRoot;
    }

    public EqObj? owner;
    public bool destroyRoot;
}
