using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class Fuse
{
    public partial class Burning
    {
        public uint id;
        public ushort subObj;
        public float start;
        public float low;
        public float high;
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

    public bool IsBurning()
    {
        return burnings.Count != 0;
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
    protected internal List<(float time, FuseAction action)> actions = [];
    protected internal bool randomize;
    protected internal List<Fuse.Burning> burnings = [];

    protected Fuse(Fuse other)
    {
        name = other.name;
        lifetime = other.lifetime;
        deathFuse = other.deathFuse;
        randomize = other.randomize;
        foreach ((float time, FuseAction action) in other.actions)
        {
            actions.Add((time, action.Clone()!));
        }
    }
}
