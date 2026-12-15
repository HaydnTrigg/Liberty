using System.Collections.Generic;
using static System.FormattableString;
using Liberty.Client.Flight;

namespace Liberty.Client.Common;

public class EffectArchetype
{
    public class EffectLight
    {
        public string Name = "";

        public float RangeScale;

        public float TimeScale;
    }

    public EffectType EffectType;

    public IdString Nickname = new();

    public VisualEffectArchetype? VisualEffect;

    public VisualEffectArchetype? GenericEffect;

    public BeamArchetype? BeamEffect;

    public ArchetypeClient.SoundArchetype? SoundEffect;

    public EffectArchetype.EffectLight Light = new();

    public float LightRadius;

    public Rgba LightColor;

    public uint LightColorValue
    {
        get => (uint)(LightColor.R | (LightColor.G << 8) | (LightColor.B << 16) | (LightColor.A << 24));
        set => LightColor.SetRgba((byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24));
    }

    public bool Looping;

    public int ReferenceCount;

    public static void Load(string file, bool redefine)
    {
        IniFileReader ini = new();
        if (ini.Open(file))
        {
            while (ini.ReadHeader())
            {
                if (ini.IsHeader("Effect"))
                {
                    EffectArchetype effect = new();
                    while (ini.ReadValue())
                    {
                        effect.Read(ini);
                    }

                    if (!s_effects.TryAdd(effect.Nickname.Id, effect))
                    {
                        if (redefine)
                        {
                            s_effects[effect.Nickname.Id].Redefine(effect);
                        }
                        else
                        {
                            GameLog.Warning($"[Effect] nickname = {effect.Nickname.GetString()} value is not unique. Aborted second version.");
                        }
                        effect.Delete();
                    }
                }
                else if (ini.IsHeader("EffectLOD"))
                {
                    EffectLods.ReadSection(ini);
                }
                else if (ini.IsHeader("EffectType"))
                {
                    EffectTypes.Read(ini);
                }
                else if (ini.IsHeader("VisEffect"))
                {
                    VisualEffectArchetype.ReadSection(ini);
                }
                else if (ini.IsHeader("BeamSpear") || ini.IsHeader("BeamBolt"))
                {
                    BeamArchetype.ReadSection(ini);
                }
            }
        }
    }

    public static void Shutdown()
    {
        foreach (EffectArchetype effect in s_effects.Values)
        {
            effect.Delete();
        }
        s_effects.Clear();

        VisualEffectArchetype.Shutdown();
    }

    public static EffectArchetype? Find(uint id)
    {
        return s_effects.GetValueOrDefault(id);
    }

    public static void WriteCensus(CensusWriter census)
    {
        census.Section("client.effect");
        foreach ((uint id, EffectArchetype? effect) in s_effects)
        {
            using CensusScope scope = new(census, $"effect 0x{id:x8}");
            census.Text("nickname", effect.Nickname.GetString());
            census.Integer("effect_type", (int)effect.EffectType);
            census.Text("vis_effect", effect.VisualEffect != null ? effect.VisualEffect.Nickname.Value : null);
            census.Text("vis_generic", effect.GenericEffect != null ? effect.GenericEffect.Nickname.Value : null);
            census.Text("vis_beam", effect.BeamEffect != null ? effect.BeamEffect.Nickname.Value : null);
            census.Hex("snd_effect", effect.SoundEffect != null ? effect.SoundEffect.Nickname.Id : 0);
            census.Text("lgt_effect", effect.Light.Name);
            census.Real("lgt_range_scale", effect.Light.RangeScale);
            census.Real("lgt_time_scale", effect.Light.TimeScale);
            census.Real("lgt_radius", effect.LightRadius);
            census.Hex("lgt_color", effect.LightColorValue);
            census.Hex("flags", effect.Looping ? 1u : 0u);
        }
        using CensusScope countScope = new(census, "effect");
        census.Integer("count", s_effects.Count);
    }

    internal static SortedDictionary<uint, EffectArchetype> s_effects = [];

    public EffectArchetype()
    {
        EffectType = EffectType.None;
        VisualEffect = null;
        GenericEffect = null;
        BeamEffect = null;
        SoundEffect = null;
        Light.RangeScale = 1.0f;
        Light.TimeScale = 1.0f;
        LightRadius = 0.0f;
        Looping = false;
        ReferenceCount = 0;
        LightColorValue = 0xFFFFFFFF;
    }

    protected virtual void Destruct()
    {
        int count = ReferenceCount;
        if (count > 0)
        {
            GameLog.Warning($"Destroying effect archetype ({Nickname.GetString()}) with {count} dangling references.");
            for (int reference = 0; reference < count; reference++)
            {
                Release();
            }
        }
    }

    public void Delete() => Destruct();

    public void Read(IniFileReader ini)
    {
        if (ini.IsValue("nickname"))
        {
            Nickname = new IdString(ini.GetValueString());
        }
        else if (ini.IsValue("effect_type"))
        {
            EffectType = EffectTypes.FromName(ini.GetValueString());
            if (EffectType == EffectType.Unknown)
            {
                GameLog.Error("unknown effect type");
            }
            else
            {
                EffectTypeInfo? definition = EffectTypes.Get(EffectType);
                if (definition != null)
                {
                    Looping = definition.RunTime < 0.0f;
                }
                else
                {
                    GameLog.Error($"EffectTypeInfo missing for EffectType ({(int)EffectType})");
                }
            }
        }
        else if (ini.IsValue("vis_effect"))
        {
            CacheString name = new(ini.GetValueString());
            VisualEffect = VisualEffectArchetype.Find(name);
        }
        else if (ini.IsValue("vis_generic"))
        {
            CacheString name = new(ini.GetValueString());
            GenericEffect = VisualEffectArchetype.Find(name);
        }
        else if (ini.IsValue("vis_beam"))
        {
            CacheString name = new(ini.GetValueString());
            BeamEffect = BeamArchetype.Find(name);
        }
        else if (ini.IsValue("snd_effect"))
        {
            IdString name = new(ini.GetValueString());
            SoundEffect = ArchetypeClient.IniSound.Find(name);
        }
        else if (ini.IsValue("lgt_effect"))
        {
            Light.Name = ini.GetValueString();
        }
        else if (ini.IsValue("lgt_range_scale"))
        {
            Light.RangeScale = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("lgt_time_scale"))
        {
            Light.TimeScale = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("lgt_radius"))
        {
            LightRadius = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("lgt_color"))
        {
            LightColor.R = (byte)FloatToInt(ini.GetValueFloat(0));
            LightColor.G = (byte)FloatToInt(ini.GetValueFloat(1));
            LightColor.B = (byte)FloatToInt(ini.GetValueFloat(2));
        }
    }

    public void Redefine(EffectArchetype other)
    {
        if (other.VisualEffect != VisualEffect)
        {
            GameLog.Warning($"{Nickname.GetString()}: 'vis_effect' changed to {(other.VisualEffect != null ? other.VisualEffect.Alchemy.Value : "NULL")}");
            VisualEffect = other.VisualEffect;
        }

        if (other.SoundEffect != SoundEffect)
        {
            GameLog.Warning($"{Nickname.GetString()}: 'snd_effect' changed to {(other.SoundEffect != null ? other.SoundEffect.GetFile() : "NULL")}");
            SoundEffect = other.SoundEffect;
        }

        if (!(other.Light.Name == Light.Name))
        {
            GameLog.Warning($"{Light.Name}: 'lgt_effect.name' changed to {other.Light.Name}.");
            Light.Name = other.Light.Name;
        }
        if (other.Light.RangeScale != Light.RangeScale)
        {
            GameLog.Warning(Invariant($"{Light.RangeScale:F2}: 'lgt_effect.range_scale' changed to {other.Light.RangeScale:F2}."));
            Light.RangeScale = other.Light.RangeScale;
        }
        if (other.Light.TimeScale != Light.TimeScale)
        {
            GameLog.Warning(Invariant($"{Light.TimeScale:F2}: 'lgt_effect.time_scale' changed to {other.Light.TimeScale:F2}."));
            Light.TimeScale = other.Light.TimeScale;
        }
        if (other.LightColorValue != LightColorValue)
        {
            GameLog.Warning($"{LightColorValue:x}: 'lgt_color_value' changed to {other.LightColorValue:x}.");
            LightColorValue = other.LightColorValue;
        }
        if (other.LightRadius != LightRadius)
        {
            GameLog.Warning(Invariant($"{LightRadius,2:F0}: 'lgt_radius' changed to {other.LightRadius,2:F0}."));
            LightRadius = other.LightRadius;
        }
        if (other.Looping != Looping)
        {
            GameLog.Warning($"{(Looping ? 1 : 0):x}: 'flags' changed to {(other.Looping ? 1 : 0):x}.");
            Looping = other.Looping;
        }
    }

    public void AddRef()
    {
        if (VisualEffect != null)
        {
            VisualEffect.AddRef();
        }
        if (SoundEffect != null)
        {
            SoundEffect.AddRef();
        }
        ++ReferenceCount;
    }

    public void Release()
    {
        if (VisualEffect != null)
        {
            VisualEffect.Release();
        }
        if (SoundEffect != null)
        {
            SoundEffect.Release();
        }
        --ReferenceCount;
    }
}
