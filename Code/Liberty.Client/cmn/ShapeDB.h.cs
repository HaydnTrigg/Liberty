
using Liberty.Files.Text;
using System.Linq;
using System.Collections.Generic;
using System.Collections;
using System;
namespace Liberty.Client;

public partial class TextureRef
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
            RenderHost.Textures!.ReleaseTexture(texture);
            texture = 0;
        }
    }

    public uint get_rp_handle(uint frame)
    {
        return get_rp_texture(frame);
    }

    public uint texture;
    public int hasAlpha;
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

public partial class ShapeMap : IEnumerable<KeyValuePair<string, Shape>>
{
    private readonly SortedDictionary<string, Shape> shapes = new(AsciiLowerCaseComparer.Instance);
    private string? cacheName;
    private Shape? cache;

    public int Count => shapes.Count;

    public Shape this[string name]
    {
        get
        {
            if (!shapes.TryGetValue(name, out Shape? shape))
            {
                shape = new Shape();
                shapes.Add(name, shape);
            }
            return shape;
        }
    }

    public Shape? lookup(string? name)
    {
        if (cache == null || !string.Equals(cacheName, name, StringComparison.OrdinalIgnoreCase))
        {
            cacheName = name;
            cache = shapes.GetValueOrDefault(name ?? "");
        }
        return cache;
    }

    public Shape? find_shape(string? name)
    {
        Shape? shape = lookup(name);
        if (shape == null)
        {
            GameLog.Warning($"Lancer/cmn/ShapeDB.h(148) : *** WARNING: ShapeDB: unable to find shape '{name}'");
        }
        return shape;
    }

    public void clear()
    {
        foreach (Shape shape in shapes.Values.Reverse())
        {
            shape.Delete();
        }
        shapes.Clear();
        cache = null;
    }

    public IEnumerator<KeyValuePair<string, Shape>> GetEnumerator() => shapes.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

public static partial class Globals
{
    public static ShapeMap effectShapes = new();
}
