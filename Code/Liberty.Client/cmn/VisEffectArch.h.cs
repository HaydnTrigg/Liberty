
namespace Liberty.Client;

public partial class VisEffectArch
{
    public VisEffectArch()
    {
        effect_crc = 0;
        flags = 0;
        references = 0;
        library = -1;
    }

    public void release_textures()
    {
        foreach (ref MaterialLibEntry? material in materials)
        {
            MaterialLib_Release(ref material);
        }
        materials.clear();
    }

    public void unload()
    {
        release_textures();
        ALELib.Release(library);
        library = -1;
    }

    public CacheString nickname = new();
    public int effect_crc;
    public UniqueCacheString alchemy = new();
    public StdVector<UniqueCacheString> textures = new();

    private byte bitfield0;
    public bool has_alpha { get => ((bitfield0 >> 0) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }
    public uint flags;
    public int references;
    public int library;
    public StdVector<MaterialLibEntry?> materials = new();
}

public partial class VisBeamArch
{
    public CacheString nickname = new();
    public int type;
    public int head_texture;
    public int trail_texture;
    public Vector tip_color;
    public Vector tail_color;
    public Vector core_color;
    public Vector sec_core_color;
    public Vector outter_color;
    public Vector sec_outter_color;
    public float head_brightness;
    public float trail_brightness;
    public float tip_length;
    public float tail_length;
    public float core_length;
    public float core_width;
    public float sec_core_width;
    public float head_width;
    public float flash_size;
    public float unknown7C;
}
