namespace Liberty.Client.Common;

public class LodRanges
{
    public LodRanges()
    {
        PartNameCrc = 0;
        MinSpecLod = 1;
        Next = null;
        foreach (ref float range in new global::System.Span<float>(Ranges))
        {
            range = -1.0f;
        }
    }

    public float[] Ranges = new float[9];

    public uint PartNameCrc;

    public int MinSpecLod;

    public LodRanges? Next;

    public LodRanges Clone()
    {
        LodRanges copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(LodRanges other)
    {
        global::System.Array.Copy(other.Ranges, Ranges, Ranges.Length);
        PartNameCrc = other.PartNameCrc;
        MinSpecLod = other.MinSpecLod;
        Next = other.Next;
    }

    public static void SetOptions(bool minSpec, float scale)
    {
        s_useMinSpecLod = minSpec;
        s_lodScale = scale;
    }

    public static float GetScale()
    {
        return s_lodScale;
    }

    public static float ApplyList(int archetype, LodRanges? lods, LodRanges? source)
    {
        return lods.Apply(archetype, source);
    }

    public static bool ReadValue(IniFileReader ini, ref LodRanges? lod)
    {
        if (ini.IsValue("LODranges"))
        {
            if (lod == null)
            {
                lod = new LodRanges();
            }

            int level;
            for (level = 0; !ini.IsValueEmpty((uint)level) && level < MaxLods; level++)
            {
                lod.Ranges[level] = ini.GetValueFloat((uint)level);
            }
            lod.Ranges[level] = -1.0f;
            if (level <= 2)
            {
                lod.MinSpecLod = 0;
            }
            return true;
        }

        if (ini.IsValue("MinSpecLOD"))
        {
            if (lod == null)
            {
                lod = new LodRanges();
            }

            lod.MinSpecLod = ini.GetValueInt(0);
            return true;
        }

        return false;
    }

    public static bool ReadSection(IniFileReader ini, ref LodRanges? list)
    {
        bool result = false;
        LodRanges? lod = null;

        while (ini.ReadValue())
        {
            if (ini.IsValue("obj"))
            {
                lod = new LodRanges();
                lod.PartNameCrc = global::Liberty.Engine.Components.DacomCrc.Compute(ini.GetValueString());
            }
            else
            {
                result = ReadValue(ini, ref lod);
            }
        }

        if (lod != null)
        {
            if (!(lod.Ranges[0] < 0.0f))
            {
                lod.Next = list;
                list = lod;
            }
        }

        return result;
    }

    public static void FreeList(ref LodRanges? list)
    {
        list = null;
    }

    public static void CopyList(ref LodRanges? list, LodRanges? source)
    {
        FreeList(ref list);

        ref LodRanges? tail = ref list;
        for (; source != null; source = source.Next)
        {
            tail = source.Clone();
            tail = ref tail.Next;
        }
    }

    public const int MaxLods = 8;

    internal static bool s_useMinSpecLod = false;

    internal static float s_lodScale = 1.0f;

    internal const double Tan35Degrees = 0.700208;

    internal const float FarRangeLimit = 15000.0f;

    internal static bool s_tooManyLodsReported = false;

    internal static bool ApplyToPart(int parent, int part, object? callbackData)
    {
        int count = 0;
        RenderHost.Renderer.GetArchetypeLodCount(part, out count);
        if (count == 0)
        {
            return true;
        }

        string? name = EngineHost.Engine.GetArchetypePartName(parent, part);
        if (name == null)
        {
            name = "Root";
        }

        if (count > MaxLods)
        {
            if (!s_tooManyLodsReported)
            {
                s_tooManyLodsReported = true;
                string text = $"number of lods({count}) in mesh exceeded max lods({MaxLods}) for {name}";
                GameLog.Error($"{text}");
            }
            count = MaxLods;
        }

        uint crc = global::Liberty.Engine.Components.DacomCrc.Compute(name);
        LodCallbackData lodData = (LodCallbackData)callbackData;
        LodRanges? lod;
        for (lod = lodData.Lods; lod != null; lod = lod.Next)
        {
            if (lod.PartNameCrc == 0 || crc == lod.PartNameCrc)
            {
                break;
            }
        }
        if (lod == null)
        {
            return true;
        }

        float nearRange = (float)(lod.Ranges[0] * lodData.Scale * Tan35Degrees);
        int firstLevel = lodData.FirstLevel;
        if (firstLevel > count)
        {
            firstLevel = count;
        }
        float farthest = lod.Ranges[count];
        bool capFarRanges = farthest < FarRangeLimit && s_lodScale * farthest > FarRangeLimit;

        int level;
        for (level = 0; level < firstLevel; level++)
        {
            if (lod.Ranges[level + 1] < 0.0f)
            {
                GameLog.Warning("top lod specified more than the number of lods in the file???");
                break;
            }
            RenderHost.Renderer.SetArchetypeLodRange(part, level, 0.0f, 0.0f);
        }

        if (level < count)
        {
            if (lod.Ranges[level] > lodData.MaxRange)
            {
                lodData.MaxRange = lod.Ranges[level];
            }

            for (; level < count && lod.Ranges[level + 1] >= 0.0f; level++)
            {
                float range = lod.Ranges[level + 1];
                if (capFarRanges && range * lodData.Scale > FarRangeLimit)
                {
                    range = level + FarRangeLimit;
                }
                float farRange = (float)(Tan35Degrees * range);
                if (range > lodData.MaxRange)
                {
                    lodData.MaxRange = range;
                }
                RenderHost.Renderer.SetArchetypeLodRange(part, level, nearRange, farRange);
                nearRange = farRange;
            }
        }

        return true;
    }

    public float Apply(int archetype, LodRanges? source)
    {
        if (source != null && source != this)
        {
            for (LodRanges? lod = this; lod != null; lod = lod.Next)
            {
                int level;
                for (level = 0; level < MaxLods && source.Ranges[level] >= 0.0f; level++)
                {
                    lod.Ranges[level] = source.Ranges[level];
                }
                lod.Ranges[level] = -1.0f;
            }
        }

        if (archetype == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return -1.0f;
        }

        LodCallbackData lodData = new();
        lodData.Lods = this;
        lodData.MaxRange = -1.0f;
        lodData.FirstLevel = s_useMinSpecLod ? MinSpecLod : 0;
        lodData.Scale = s_lodScale;

        if (EngineHost.Engine.IsArchetypeCompound(archetype))
        {
            EngineHost.Engine.EnumerateArchetypeParts(archetype, (parent, part) => ApplyToPart(parent, part, lodData));
        }
        else
        {
            ApplyToPart(global::Liberty.Engine.Scene.SceneEngine.InvalidIndex, archetype, lodData);
        }
        return lodData.MaxRange;
    }
}
