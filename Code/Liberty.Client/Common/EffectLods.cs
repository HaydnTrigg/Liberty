using System;
using Liberty.Client.Flight;

namespace Liberty.Client.Common;

public static class EffectLods
{
    internal static readonly string?[] s_typeNames = { "none", "lod_type_trail", "lod_type_weapon", "lod_type_small", "lod_type_medium", "lod_type_large", "lod_type_small_distant" };

    public static void ReadSection(IniFileReader ini)
    {
        if (!ini.ReadValue() || !ini.IsValue("type"))
        {
            return;
        }

        string? type = ini.GetValueString();
        ScreenSizes? lod = null;
        for (EffectLodType lodType = EffectLodType.Trail; lodType <= EffectLodType.SmallDistant; lodType++)
        {
            if (string.Equals(type, s_typeNames[(int)lodType], StringComparison.OrdinalIgnoreCase))
            {
                lod = s_screenSizes[(int)lodType];
                break;
            }
        }

        if (lod == null)
        {
            GameLog.Error($"invalid LOD type ({type})");
            return;
        }

        while (ini.ReadValue())
        {
            if (ini.IsValue("max_lod_screen_size"))
            {
                lod.MaxLodScreenSize = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("min_lod_screen_size"))
            {
                lod.MinLodScreenSize = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("min_screen_size"))
            {
                lod.MinScreenSize = ini.GetValueFloat(0);
            }
        }
    }

    public static bool GetScale(EffectType effectType, global::Liberty.Engine.Cameras.IRenderCamera camera, float distance, ref float scale)
    {
        EffectTypeInfo? definition = EffectTypes.Get(effectType);
        if (definition != null && definition.LodType != EffectLodType.None)
        {
            return s_screenSizes[(int)definition.LodType].GetScale(camera, distance, definition.Radius, ref scale);
        }

        scale = 1.0f;
        return true;
    }

    public class ScreenSizes
    {
        public bool GetScale(global::Liberty.Engine.Cameras.IRenderCamera camera, float distance, float radius, ref float scale)
        {
            if (distance < 1e-5)
            {
                scale = 1.0f;
                return true;
            }

            float size = camera.HorizontalProjectionConstant * camera.ZNear * (radius / distance);
            bool visible = size > MinScreenSize;
            if (!visible)
            {
                scale = 0.0f;
            }
            else
            {
                float fraction = (size - MinLodScreenSize) / (MaxLodScreenSize - MinLodScreenSize);
                scale = fraction > 1.0f ? 1.0f : fraction < 0.0f ? 0.0f : fraction;
            }
            return visible;
        }

        public float MaxLodScreenSize = -1.0f;

        public float MinLodScreenSize = -1.0f;

        public float MinScreenSize = -1.0f;
    }

    internal static ScreenSizes[] s_screenSizes = Arrays.New<ScreenSizes>((int)EffectLodType.SmallDistant + 1);
}
