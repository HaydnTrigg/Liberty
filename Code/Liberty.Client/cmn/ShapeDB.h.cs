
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
