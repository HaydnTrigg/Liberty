
namespace Liberty.Client;

public partial struct ShapeNameLess
{
    public readonly bool Invoke(string a, string b)
    {
        return CRuntime.StrICmp(a, b) < 0;
    }
}

public partial class TextureRef : IClone<TextureRef>
{
    public TextureRef()
    {
        texture = 0;
        hasAlpha = -1;
    }

    protected virtual void Destruct()
    {
        release();
    }

    public void Delete() => Destruct();

    public void release()
    {
        if (texture != 0)
        {
            ClientDALib.TextureLib!.ReleaseTexture(texture);
            texture = 0;
        }
    }

    public uint get_rp_handle(uint frame)
    {
        return get_rp_texture(frame);
    }

    public uint texture;
    public int hasAlpha;

    public TextureRef Clone()
    {
        TextureRef copy = new();
        copy.texture = 0;
        copy.set(texture);
        copy.hasAlpha = hasAlpha;
        return copy;
    }

    public void CopyFrom(TextureRef other)
    {
        texture = other.texture;
        hasAlpha = other.hasAlpha;
    }
}

public partial class Shape : TextureRef
{
    public void set_texture(uint id)
    {
        set(id);
        if (texture != 0)
        {
            set_rect(0.0f, 0.0f, 0.0f, 0.0f, -1.0f, -1.0f, -1.0f, -1.0f);
        }
    }

    public float u0;
    public float v0;
    public float u1;
    public float v1;
    public int width;
    public int height;
    public float scale_x;
    public float scale_y;
    public float offset_x;
    public float offset_y;

    public new Shape Clone()
    {
        Shape copy = new();
        copy.texture = 0;
        copy.set(texture);
        copy.hasAlpha = hasAlpha;
        copy.u0 = u0;
        copy.v0 = v0;
        copy.u1 = u1;
        copy.v1 = v1;
        copy.width = width;
        copy.height = height;
        copy.scale_x = scale_x;
        copy.scale_y = scale_y;
        copy.offset_x = offset_x;
        copy.offset_y = offset_y;
        return copy;
    }

    public void CopyFrom(Shape other)
    {
        base.CopyFrom(other);
        u0 = other.u0;
        v0 = other.v0;
        u1 = other.u1;
        v1 = other.v1;
        width = other.width;
        height = other.height;
        scale_x = other.scale_x;
        scale_y = other.scale_y;
        offset_x = other.offset_x;
        offset_y = other.offset_y;
    }
}

public partial class ShapeMap : StdMap<string, Shape>
{
    public ShapeMap() : base(StdLess.Create<string>(new ShapeNameLess().Invoke), () => new Shape())
    {
        cache = end();
    }

    public StdMap<string, Shape>.Iterator lookup(string? name)
    {
        string key = Text.Fit(name, 23);
        if (cache == end() || CRuntime.StrICmp(cache.Value.first, key) != 0)
        {
            cache = find(key);
        }
        return cache;
    }

    public Shape? find_shape(string? name)
    {
        StdMap<string, Shape>.Iterator it = lookup(name);
        if (it == end())
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: ShapeDB: unable to find shape '%s'", "Lancer/cmn/ShapeDB.h", 148, name);
            return null;
        }
        return it.Value.second;
    }

    public new void clear()
    {
        for (StdMap<string, Shape>.ReverseIterator it = rbegin(); it != rend(); ++it)
        {
            it.Value.second.Delete();
        }
        base.clear();
        cache = end();
    }

    public StdMap<string, Shape>.Iterator cache = new();
}

public static partial class Globals
{
    public static ShapeMap effectShapes = new();
}
