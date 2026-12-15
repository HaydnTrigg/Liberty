using System;
using System.Collections.Generic;

namespace Liberty.Client.Common;

public class BeamArchetype
{
    public CacheString Nickname = new();

    public BeamType Type;

    public BeamHeadTexture HeadTexture;

    public BeamTrailTexture TrailTexture;
    public Vector TipColor;
    public Vector TailColor;
    public Vector CoreColor;

    public Vector SecondaryCoreColor;

    public Vector OuterColor;

    public Vector SecondaryOuterColor;
    public float HeadBrightness;
    public float TrailBrightness;
    public float TipLength;
    public float TailLength;
    public float CoreLength;
    public float CoreWidth;

    public float SecondaryCoreWidth;
    public float HeadWidth;
    public float FlashSize;

    public static void ReadSection(IniFileReader ini)
    {
        BeamArchetype? beam = null;

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                CacheString nickname = new(ini.GetValueString());
                if (!BeamArchetype.s_beams.TryGetValue(nickname.Value, out beam))
                {
                    beam = new BeamArchetype();
                    BeamArchetype.s_beams.Add(nickname.Value, beam);
                }
                beam.Nickname = nickname;
                if (ini.IsHeader("BeamSpear"))
                {
                    beam.Type = BeamType.Spear;
                }
                else if (ini.IsHeader("BeamBolt"))
                {
                    beam.Type = BeamType.Bolt;
                }
            }
            else if (beam != null)
            {
                beam.Read(ini);
            }
        }

        if (beam != null)
        {
            beam.Validate();
        }
    }

    public static BeamArchetype? Find(in CacheString nickname)
    {
        return BeamArchetype.s_beams.GetValueOrDefault(nickname.Value);
    }

    internal static SortedDictionary<string, BeamArchetype> s_beams = new(StringComparer.Ordinal);

    public BeamArchetype()
    {
        HeadTexture = BeamHeadTexture.Star;
        TrailTexture = BeamTrailTexture.Wide;
        TipColor = new Vector(1.0f, 1.0f, 1.0f);
        TailColor = new Vector(1.0f, 1.0f, 1.0f);
        CoreColor = new Vector(1.0f, 1.0f, 1.0f);
        SecondaryCoreColor = new Vector(1.0f, 1.0f, 1.0f);
        OuterColor = new Vector(1.0f, 1.0f, 1.0f);
        SecondaryOuterColor = new Vector(1.0f, 1.0f, 1.0f);
        HeadBrightness = 1.0f;
        TrailBrightness = 1.0f;
        TipLength = 1.0f;
        TailLength = 1.0f;
        CoreLength = 1.0f;
        CoreWidth = 1.0f;
        SecondaryCoreWidth = 1.0f;
        HeadWidth = 1.0f;
        FlashSize = 1.0f;
    }

    public void Read(IniFileReader ini)
    {
        if (ini.IsValue("tip_color"))
        {
            TipColor = ini.GetVector() / 255.0f;
        }
        else if (ini.IsValue("tail_color"))
        {
            TailColor = ini.GetVector() / 255.0f;
        }
        else if (ini.IsValue("core_color"))
        {
            CoreColor = ini.GetVector() / 255.0f;
        }
        else if (ini.IsValue("sec_core_color"))
        {
            SecondaryCoreColor = ini.GetVector() / 255.0f;
        }
        else if (ini.IsValue("outter_color"))
        {
            OuterColor = ini.GetVector() / 255.0f;
        }
        else if (ini.IsValue("sec_outter_color"))
        {
            SecondaryOuterColor = ini.GetVector() / 255.0f;
        }
        else if (ini.IsValue("tip_length"))
        {
            TipLength = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("tail_length"))
        {
            TailLength = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("core_length"))
        {
            CoreLength = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("core_width"))
        {
            CoreWidth = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("sec_core_width"))
        {
            SecondaryCoreWidth = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("head_brightness"))
        {
            HeadBrightness = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("trail_brightness"))
        {
            TrailBrightness = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("flash_size"))
        {
            FlashSize = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("head_width"))
        {
            HeadWidth = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("head_texture"))
        {
            HeadTexture = string.CompareOrdinal(ini.GetValueString(), "ball") == 0 ? BeamHeadTexture.Ball : BeamHeadTexture.Star;
        }
        else if (ini.IsValue("trail_texture"))
        {
            TrailTexture = string.CompareOrdinal(ini.GetValueString(), "thin") == 0 ? BeamTrailTexture.Thin : BeamTrailTexture.Wide;
        }
    }

    public void Validate()
    {
        if (TipLength < CoreWidth)
        {
            TipLength = CoreWidth;
        }

        if (Type == BeamType.Spear)
        {
            if (TailLength < CoreWidth)
            {
                TailLength = CoreWidth;
            }
        }
        else if (Type == BeamType.Bolt)
        {
            if (TailLength < SecondaryCoreWidth)
            {
                TailLength = SecondaryCoreWidth;
            }
        }

        if (HeadWidth < CoreWidth)
        {
            HeadWidth = CoreWidth;
        }

        if (HeadBrightness < 0.01f)
        {
            HeadBrightness = 0.01f;
        }
        else if (HeadBrightness > 1.0f)
        {
            HeadBrightness = 1.0f;
        }

        if (TrailBrightness < 0.01f)
        {
            TrailBrightness = 0.01f;
        }
        else if (TrailBrightness > 1.0f)
        {
            TrailBrightness = 1.0f;
        }
    }
}
