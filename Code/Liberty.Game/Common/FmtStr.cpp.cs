using static Liberty.Game.Common.FmtStr_cpp;

namespace Liberty.Game.Common;

public partial class FmtStr
{
    public partial class Val
    {
        public Val(ushort type, object? value, byte index)
        {
            next = null;
            this.value = value;
            this.type = type;
            flags = index;
        }

        public Val(global::System.ReadOnlySpan<byte> flattened)
        {
            next = null;
            InitFromVoid(flattened);
        }

        public Val(global::System.ReadOnlySpan<byte> flattened, ref int size)
        {
            next = null;
            size = InitFromVoid(flattened);
        }

        protected virtual void Destruct()
        {
            switch (type)
            {
                case '!':
                    ((FmtStr?)value)?.Delete();
                    break;
                case 'N':
                    break;
            }
        }

        public void Delete() => Destruct();

        public bool Equal(FmtStr.Val other)
        {
            if (type != other.type)
            {
                return false;
            }
            switch (type)
            {
                case 'N':
                    return ((NavMarker)value!).Equal((NavMarker)other.value!);
                case '!':
                    return ((FmtStr)value!).Equal((FmtStr)other.value!);
                default:
                    return (uint)(value ?? 0u) == (uint)(other.value ?? 0u);
            }
        }

        public uint flatten(global::System.Span<byte> buffer, uint size)
        {
            if (get_flattened_size() > size)
            {
                return 0;
            }
            global::System.Span<byte> p = buffer;
            global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(p, type);
            p[2] = flags;
            uint written = 3;
            switch (type)
            {
                case '!':
                    written += (uint)((FmtStr)value!).flatten(p[3..], size - 3);
                    break;
                case 'N':
                    {
                        NavMarker marker = (NavMarker)value!;
                        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(p[3..], marker.system);
                        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(p[7..], marker.idsName);
                        global::System.Runtime.InteropServices.MemoryMarshal.Write(p[11..], in marker.pos);
                        written += NavMarker.Size;
                    }
                    break;
                default:
                    {
                        uint bits = (uint)(value ?? 0u);
                        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(p[3..], bits);
                        written += sizeof(uint);
                    }
                    break;
            }
            return written;
        }

        private int InitFromVoid(global::System.ReadOnlySpan<byte> flattened)
        {
            global::System.ReadOnlySpan<byte> p = flattened;
            type = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(p);
            flags = p[2];
            switch (type)
            {
                case '!':
                    {
                        FmtStr text = new FmtStr();
                        value = text;
                        return text.unflatten(p[3..], 0) + 3;
                    }
                case 'N':
                    {
                        NavMarker marker = new NavMarker();
                        marker.system = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(p[3..]);
                        marker.idsName = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(p[7..]);
                        marker.pos = global::System.Runtime.InteropServices.MemoryMarshal.Read<Vector>(p[11..]);
                        value = marker;
                        return 3 + NavMarker.Size;
                    }
                default:
                    {
                        uint bits;
                        bits = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(p[3..]);
                        value = AsValue(bits);
                        return 3 + sizeof(uint);
                    }
            }
        }
    }
}

public partial class FmtStr
{
    public FmtStr(uint string_id, FmtStr.Val? first)
    {
        vals = null;
        strid = string_id;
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
        copy_values(first);
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public bool Equal(FmtStr other)
    {
        if (strid != other.strid)
        {
            return false;
        }
        Val? a = vals;
        Val? b = other.vals;
        while (a != null && b != null)
        {
            if (!a.Equal(b))
            {
                return false;
            }
            a = a.next;
            b = b.next;
        }
        return a == b;
    }

    public void append(FmtStr.Val? value)
    {
        if (value == null)
        {
            return;
        }
        if (vals == null)
        {
            vals = value;
            return;
        }
        Val link = vals;
        while (link.next != null)
        {
            link = link.next;
        }
        link.next = value;
    }

    public int append_void(global::System.ReadOnlySpan<byte> data)
    {
        int size = 0;
        append(new Val(data, ref size));
        return size;
    }

    public void append_nav_marker(FmtStr.NavMarker marker)
    {
        append(new Val('N', marker.Clone(), nav_markers++));
    }

    public void append_system(uint system)
    {
        append(new Val('S', AsValue(system), systems++));
    }

    public void append_base(uint @base)
    {
        append(new Val('B', AsValue(@base), bases++));
    }

    public void append_string(uint string_id)
    {
        append(new Val('s', AsValue(string_id), strings++));
    }

    public void append_good(uint good)
    {
        append(new Val('G', AsValue(good), goods++));
    }

    public void append_int(uint number)
    {
        append(new Val('d', AsValue(number), ints++));
    }

    public void append_rep_instance(int vibe)
    {
        append(new Val('R', AsValue((uint)vibe), rep_instances++));
    }

    public void append_rep_group(uint group)
    {
        append(new Val('F', AsValue(group), rep_groups++));
    }

    public void append_zone_id(uint zone)
    {
        append(new Val('Z', AsValue(zone), zones++));
    }

    public void append_spaceobj_id(uint @object)
    {
        append(new Val('O', AsValue(@object), spaceobjs++));
    }

    public void append_fmt_str(FmtStr text)
    {
        append(new Val('!', text.Clone(), fmt_strs++));
    }

    public void append_installation(int installation)
    {
        append(new Val('I', AsValue((uint)installation), installations++));
    }

    public void append_loot(int loot)
    {
        append(new Val('L', AsValue((uint)loot), loots++));
    }

    public void begin_mad_lib(uint string_id)
    {
        strid = string_id;
    }

    public void end_mad_lib()
    {
    }

    public void destroy()
    {
        Val? value = vals;
        while (value != null)
        {
            Val? next = value.next;
            value.Delete();
            value = next;
        }
        vals = null;
    }

    private void copy_values(FmtStr.Val? first)
    {
        Val? copies = null;
        Val? link = null;
        for (Val? value = first; value != null; value = value.next)
        {
            Val copy = value.Clone();
            if (link == null)
            {
                copies = copy;
            }
            else
            {
                link.next = copy;
            }
            link = copy;
        }
        destroy();
        vals = copies;
    }

    public int flatten(global::System.Span<byte> buffer, uint size)
    {
        if (get_flattened_size() > size)
        {
            return 0;
        }
        global::System.Span<byte> p = buffer;
        uint left = size;

        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(p, strid);
        p = p[4..];
        left -= 4;

        ushort count = 0;
        for (Val? value = vals; value != null; value = value.next)
        {
            count++;
        }
        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(p, count);
        p = p[2..];
        left -= 2;

        for (Val? value = vals; value != null; value = value.next)
        {
            uint written = value.flatten(p, left);
            p = p[(int)written..];
            left -= written;
        }
        return (int)(size - left);
    }

    public int unflatten(global::System.ReadOnlySpan<byte> buffer, uint size)
    {
        clear();
        if (buffer.IsEmpty)
        {
            return 0;
        }
        if (size != 0 && FlattenedSize(buffer, size) < 0)
        {
            return (int)size;
        }

        global::System.ReadOnlySpan<byte> p = buffer;
        strid = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(p);
        p = p[4..];
        ushort count;
        count = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(p);
        p = p[2..];

        Val? link = null;
        for (int i = 0; i < count; i++)
        {
            int read = 0;
            Val val = new Val(p, ref read);
            if (link == null)
            {
                vals = val;
            }
            else
            {
                link.next = val;
            }
            p = p[read..];
            link = val;
        }
        return buffer.Length - p.Length;
    }
}

internal static partial class FmtStr_cpp
{
    internal static object? AsValue(uint value)
    {
        return value;
    }

    internal static int FlattenedSize(global::System.ReadOnlySpan<byte> p, uint size, int depth = 0)
    {
        if (size < 6)
        {
            return -1;
        }
        ushort count;
        count = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(p[4..]);
        uint read = 6;
        for (int i = 0; i < count; i++)
        {
            if (size - read < 3)
            {
                return -1;
            }
            ushort type;
            type = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(p[(int)read..]);
            read += 3;
            int bytes = sizeof(uint);
            if (type == '!')
            {
                bytes = depth < FmtStr.MAX_NESTING ? FlattenedSize(p[(int)read..], size - read, depth + 1) : -1;
            }
            else if (type == 'N')
            {
                bytes = FmtStr.NavMarker.Size;
            }
            if (bytes < 0 || size - read < (uint)bytes)
            {
                return -1;
            }
            read += (uint)bytes;
        }
        return (int)read;
    }
}
