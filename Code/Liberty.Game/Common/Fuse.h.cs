
namespace Liberty.Game.Common;

public partial struct FuseBurn
{
    public uint unknown00;
    public ushort id;
    public float time;
    public float unknown0C;
    public float unknown10;
}

public partial class Fuse : IClone<Fuse>
{
    public partial class Burning : IClone<Burning>
    {
        public uint id;
        public ushort subObj;
        public float start;
        public float low;
        public float high;

        public Burning Clone()
        {
            Burning copy = new Burning();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Burning other)
        {
            id = other.id;
            subObj = other.subObj;
            start = other.start;
            low = other.low;
            high = other.high;
        }
    }

    public Fuse(in ID_String name, float lifetime = -1.0f)
    {
        this.name = name;
        this.lifetime = lifetime;
        deathFuse = false;
        randomize = false;
    }

    public Fuse() : this(new ID_String(""), -1.0f)
    {
    }

    public int ActionCount()
    {
        return actions.size();
    }

    public bool IsBurning()
    {
        return burnings.size() != 0;
    }

    public bool IsDeathFuse()
    {
        return deathFuse;
    }

    public float Lifetime()
    {
        return lifetime;
    }

    public ref readonly ID_String Name()
    {
        return ref name;
    }

    protected internal ID_String name = new();
    protected internal float lifetime;
    protected internal bool deathFuse;
    protected internal StdMultiMap<float, FuseAction?> actions = new();
    protected internal bool randomize;
    protected internal StdList<Fuse.Burning> burnings = new(() => new Fuse.Burning());

    public Fuse Clone()
    {
        return new Fuse(this);
    }

    protected Fuse(Fuse other)
    {
        name = other.name;
        lifetime = other.lifetime;
        deathFuse = other.deathFuse;
        randomize = other.randomize;
        for (StdMultiMap<float, FuseAction?>.Iterator it = other.actions.begin(); it != other.actions.end(); ++it)
        {
            actions.insert(new StdPair<float, FuseAction?>(it.Value.first, it.Value.second!.Clone()));
        }
    }

    public void CopyFrom(Fuse other)
    {
        name = other.name;
        lifetime = other.lifetime;
        deathFuse = other.deathFuse;
        actions.CopyFrom(other.actions);
        randomize = other.randomize;
        burnings.CopyFromDeep(other.burnings);
    }
}
