
namespace Liberty.Client;

public partial class EffectArch
{
    public partial class LightEffect
    {
        public string name { get; set => field = Text.Fit(value, 31); } = "";
        public float range_scale;
        public float time_scale;
    }

    public int effect_type;
    public ID_String nickname = new();
    public VisEffectArch? vis_effect;
    public CacheString vis_effect_name = new();
    public VisEffectArch? vis_generic;
    public VisBeamArch? vis_beam;
    public Archetype_Client.ISound? snd_effect;
    public EffectArch.LightEffect lgt_effect = new();
    public float lgt_radius;
    public RGBA lgt_color;
    public uint lgt_color_value
    {
        get => (uint)(lgt_color.r | (lgt_color.g << 8) | (lgt_color.b << 16) | (lgt_color.a << 24));
        set => lgt_color.set_rgba((byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24));
    }
    public bool looping { get => (flags & 0x1) != 0; set => flags = (flags & ~0x1u) | (value ? 1u : 0u); }
    public uint flags;
    public int refs;
}
