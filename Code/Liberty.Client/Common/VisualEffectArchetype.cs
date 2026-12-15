using System;
using System.Collections.Generic;
using Liberty.Client.Flight;

namespace Liberty.Client.Common;

public class VisualEffectArchetype
{
    public VisualEffectArchetype()
    {
        EffectCrc = 0;
        ReferenceCount = 0;
        AlchemyLibraryId = -1;
    }

    public void ReleaseTextures()
    {
        foreach (ModelLibraries loaded in TextureLibraries)
        {
            ModelLibraries? material = loaded;
            ModelLibraryRegister.Release(ref material);
        }
        TextureLibraries.Clear();
    }

    public void Unload()
    {
        ReleaseTextures();
        AlchemyLibraries.Release(AlchemyLibraryId);
        AlchemyLibraryId = -1;
    }

    public CacheString Nickname = new();

    public int EffectCrc;

    public UniqueCacheString Alchemy = new();

    public List<UniqueCacheString> Textures = [];

    public int ReferenceCount;

    public int AlchemyLibraryId;

    public List<ModelLibraries> TextureLibraries = [];

    public static void ReadSection(IniFileReader ini)
    {
        VisualEffectArchetype? effect = null;

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                CacheString nickname = new(ini.GetValueString());
                if (!VisualEffectArchetype.s_effects.TryGetValue(nickname.Value, out effect))
                {
                    effect = new VisualEffectArchetype();
                    VisualEffectArchetype.s_effects.Add(nickname.Value, effect);
                }
                effect.Nickname = nickname;
            }
            else if (effect != null)
            {
                effect.Read(ini);
            }
        }
    }

    public static VisualEffectArchetype? Find(in CacheString nickname)
    {
        return VisualEffectArchetype.s_effects.GetValueOrDefault(nickname.Value);
    }

    public static void Shutdown()
    {
        if (RenderHost.Alchemy != null)
        {
            RenderHost.Alchemy.Nodes.ClearNodes();
        }
        if (RenderHost.Alchemy?.Runtime.EffectLibrary != null)
        {
            RenderHost.Alchemy.Runtime.EffectLibrary.Shutdown();
        }
    }

    public static void WriteCensus(CensusWriter census)
    {
        census.Section("client.effect_lod");
        for (int type = (int)EffectLodType.Trail; type <= (int)EffectLodType.SmallDistant; type++)
        {
            using CensusScope scope = new(census, $"effect_lod[{type}]");
            census.Real("max_lod_screen_size", EffectLods.s_screenSizes[type].MaxLodScreenSize);
            census.Real("min_lod_screen_size", EffectLods.s_screenSizes[type].MinLodScreenSize);
            census.Real("min_screen_size", EffectLods.s_screenSizes[type].MinScreenSize);
        }

        census.Section("client.vis_effect");
        foreach (VisualEffectArchetype effect in VisualEffectArchetype.s_effects.Values)
        {
            using CensusScope scope = new(census, $"vis_effect {effect.Nickname.Value}");
            census.Integer("effect_crc", effect.EffectCrc);
            census.Text("alchemy", effect.Alchemy.Value);
            census.Integer("textures.count", effect.Textures.Count);
            for (int textureIndex = 0; textureIndex < effect.Textures.Count; textureIndex++)
            {
                using CensusScope element = new(census, $"textures[{(uint)textureIndex}]");
                census.Text("", effect.Textures[textureIndex].Value);
            }
        }
        {
            using CensusScope scope = new(census, "vis_effect");
            census.Integer("count", VisualEffectArchetype.s_effects.Count);
        }

        census.Section("client.vis_beam");
        foreach (BeamArchetype beam in BeamArchetype.s_beams.Values)
        {
            using CensusScope scope = new(census, $"vis_beam {beam.Nickname.Value}");
            census.Integer("type", (int)beam.Type);
            census.Integer("head_texture", (int)beam.HeadTexture);
            census.Integer("trail_texture", (int)beam.TrailTexture);
            census.Vector("tip_color", beam.TipColor);
            census.Vector("tail_color", beam.TailColor);
            census.Vector("core_color", beam.CoreColor);
            census.Vector("sec_core_color", beam.SecondaryCoreColor);
            census.Vector("outter_color", beam.OuterColor);
            census.Vector("sec_outter_color", beam.SecondaryOuterColor);
            census.Real("head_brightness", beam.HeadBrightness);
            census.Real("trail_brightness", beam.TrailBrightness);
            census.Real("tip_length", beam.TipLength);
            census.Real("tail_length", beam.TailLength);
            census.Real("core_length", beam.CoreLength);
            census.Real("core_width", beam.CoreWidth);
            census.Real("sec_core_width", beam.SecondaryCoreWidth);
            census.Real("head_width", beam.HeadWidth);
            census.Real("flash_size", beam.FlashSize);
        }
        using CensusScope countScope = new(census, "vis_beam");
        census.Integer("count", BeamArchetype.s_beams.Count);
    }

    internal static SortedDictionary<string, VisualEffectArchetype> s_effects = new(StringComparer.Ordinal);

    public void Read(IniFileReader ini)
    {
        if (ini.IsValue("effect_crc"))
        {
            EffectCrc = ini.GetValueInt(0);
        }
        else if (ini.IsValue("alchemy"))
        {
            Alchemy = new UniqueCacheString(ini.GetValueString());
        }
        else if (ini.IsValue("textures"))
        {
            Textures.Add(new UniqueCacheString(ini.GetValueString()));
        }
    }

    public void AddRef()
    {
        if (ReferenceCount <= 0)
        {
            if (TextureLibraries.Count != Textures.Count)
            {
                ReleaseTextures();
                LoadTextures();
            }

            if (Alchemy.Value.Length != 0)
            {
                AlchemyLibraryId = AlchemyLibraries.Load(Alchemy);
            }
            else
            {
                GameLog.Error("[VisEffect]: Missing ale file name!");
            }
        }

        ReferenceCount++;
    }

    public void Release()
    {
        if (--ReferenceCount == 0)
        {
            Unload();
        }
    }

    public void LoadTextures()
    {
        for (int textureIndex = 0; textureIndex < Textures.Count;)
        {
            ModelLibraries? library = ModelLibraryRegister.Load(Textures[textureIndex], true, -1);
            if (library != null)
            {
                TextureLibraries.Add(library);
                textureIndex++;
            }
            else
            {
                GameLog.Error($"[VisEffect] temp: Failed to load texture library: {Textures[textureIndex].Value}.  Removing from txm list.");
                Textures.RemoveAt(textureIndex);
            }
        }
    }
}
