
namespace Liberty.Game.Common;

public partial class FmtStr
{
    public const int MAX_NESTING = 8;

    public partial class NavMarker
    {
        public const int Size = 20;

        public bool Equal(FmtStr.NavMarker marker)
        {
            return system == marker.system && idsName == marker.idsName && pos.Equal(marker.pos, 0.1f);
        }

        public uint system;
        public uint idsName;
        public Vector pos;

        public NavMarker Clone()
        {
            NavMarker copy = new NavMarker();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(NavMarker other)
        {
            system = other.system;
            idsName = other.idsName;
            pos = other.pos;
        }
    }

    public partial class Val
    {
        public uint get_flattened_size()
        {
            uint size = 3;
            switch (type)
            {
                case '!':
                    size += ((FmtStr)value!).get_flattened_size();
                    break;
                case 'N':
                    size += NavMarker.Size;
                    break;
                default:
                    size += sizeof(uint);
                    break;
            }
            return size;
        }

        public FmtStr.Val? next;
        public object? value;
        public ushort type;
        public byte flags;

        public Val Clone()
        {
            Val copy = new Val(0, null, 0);
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Val other)
        {
            Val old = new Val(type, value, flags);
            next = other.next;
            value = other.value;
            type = other.type;
            flags = other.flags;
            switch (type)
            {
                case '!':
                    value = ((FmtStr)other.value!).Clone();
                    break;
                case 'N':
                    value = ((NavMarker)other.value!).Clone();
                    break;
            }
            old.Delete();
        }
    }

    public FmtStr()
    {
        vals = null;
        strid = 0;
        nav_markers = 0;
        systems = 0;
        bases = 0;
        strings = 0;
        goods = 0;
        unknown0D = 0;
        ints = 0;
        rep_instances = 0;
        rep_groups = 0;
        zones = 0;
        spaceobjs = 0;
        fmt_strs = 0;
        installations = 0;
        loots = 0;
    }

    public void clear()
    {
        destroy();
        Zero();
    }

    public uint get_flattened_size()
    {
        uint size = 6;
        for (Val? val = vals; val != null; val = val.next)
        {
            size += val.get_flattened_size();
        }
        return size;
    }

    public FmtStr.Val? find_val(byte index, ushort type)
    {
        for (Val? val = vals; val != null; val = val.next)
        {
            if (val.type == type && val.flags == index)
            {
                return val;
            }
        }
        return null;
    }

    public FmtStr.Val? vals;
    public uint strid;

    public byte nav_markers;
    public byte systems;
    public byte bases;
    public byte strings;
    public byte goods;
    public byte unknown0D;
    public byte ints;
    public byte rep_instances;
    public byte rep_groups;
    public byte zones;
    public byte spaceobjs;
    public byte fmt_strs;
    public byte installations;
    public byte loots;

    public FmtStr Clone()
    {
        FmtStr copy = new FmtStr();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(FmtStr other)
    {
        strid = other.strid;
        copy_values(other.vals);
        rep_groups = other.rep_groups;
        rep_instances = other.rep_instances;
        nav_markers = other.nav_markers;
        systems = other.systems;
        bases = other.bases;
        strings = other.strings;
        goods = other.goods;
        unknown0D = other.unknown0D;
        ints = other.ints;
        zones = other.zones;
        spaceobjs = other.spaceobjs;
        fmt_strs = other.fmt_strs;
        installations = other.installations;
        loots = other.loots;
    }

    public void Zero()
    {
        vals = null;
        strid = 0;
        nav_markers = 0;
        systems = 0;
        bases = 0;
        strings = 0;
        goods = 0;
        unknown0D = 0;
        ints = 0;
        rep_instances = 0;
        rep_groups = 0;
        zones = 0;
        spaceobjs = 0;
        fmt_strs = 0;
        installations = 0;
        loots = 0;
    }
}
