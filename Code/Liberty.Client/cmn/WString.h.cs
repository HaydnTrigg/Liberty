
namespace Liberty.Client;

public partial class WString : IClone<WString>
{
    public WString()
    {
        str = null;
        size = 0;
    }

    public WString(string? s)
    {
        str = null;
        size = 0;
        assign(s);
    }

    public WString Clone()
    {
        WString copy = new();
        copy.assign(str);
        return copy;
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public WString CopyFrom(WString other)
    {
        assign(other.str);
        return this;
    }

    public WString CopyFrom(string? s)
    {
        assign(s);
        return this;
    }

    public void destroy()
    {
        if (str != null)
        {
            str = null;
            size = 0;
        }
    }

    public void clear()
    {
        if (str != null && str.Length != 0)
            str = "";
    }

    public void reserve(uint n)
    {
        if (n > size)
        {
            if (str == null)
                str = "";
            size = n;
        }
    }

    public bool empty()
    {
        return str == null || str.Length == 0;
    }

    public uint get_size()
    {
        return size;
    }

    public new string? ToString()
    {
        return str;
    }

    public uint length()
    {
        return str != null ? (uint)str.Length : 0;
    }

    public void append(string? s)
    {
        uint count = (uint)s!.Length;
        if (count > 0)
        {
            uint start = length();
            reserve(start + count + 1);
            str += s;
        }
    }

    public WString AddAssign(string? s)
    {
        append(s);
        return this;
    }

    public bool NotEqual(string? s)
    {
        if (ReferenceEquals(str, s))
            return false;
        return CRuntime.WcsCmp(s ?? "", str ?? "") != 0;
    }

    public void assign(string? s, uint length = ~0u)
    {
        if (s != null)
        {
            if (length == ~0u)
                length = (uint)s.Length;
            reserve(length + 1);
            str = length < (uint)s.Length ? s.Substring(0, (int)length) : s;
        }
        else
            clear();
    }

    public string? str;
    public uint size;
}

public static partial class Globals
{
    public static void AssignResource(WString text, uint ids)
    {
        string buffer = "";
        int length = LoadResourceString(ids, ref buffer, 4096);
        if (length == 0)
            text.assign("IDS?");
        else
            text.assign(buffer, (uint)length);
    }
}
