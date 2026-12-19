using System;
using Liberty.Engine.Scene;
using Liberty.Platform;

namespace Liberty.Client.Common;

public class LodRanges
{
    public LodRanges()
    {
        MinSpecLod = 1;
        foreach (ref float range in new Span<float>(Ranges))
        {
            range = -1.0f;
        }
    }

    public readonly float[] Ranges = new float[9];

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
        Array.Copy(other.Ranges, Ranges, Ranges.Length);
        PartNameCrc = other.PartNameCrc;
        MinSpecLod = other.MinSpecLod;
        Next = other.Next;
    }

    public static void SetOptions(bool minSpec, float scale)
    {
        s_useMinSpecLod = minSpec;
        Scale = scale;
    }

    public static float ApplyList(EngineArchetype? archetype, LodRanges lods, LodRanges? source) => lods.Apply(archetype, source);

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
                lod.PartNameCrc = DacomCrc.Compute(ini.GetValueString());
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

    public static LodRanges? CopyList(LodRanges? source)
    {
        LodRanges? list = null;
        ref LodRanges? tail = ref list;
        for (; source != null; source = source.Next)
        {
            tail = source.Clone();
            tail = ref tail.Next;
        }
        return list;
    }

    public const int MaxLods = 8;

    internal static bool s_useMinSpecLod;

    public static float Scale { get; internal set; } = 1.0f;

    internal const double Tan35Degrees = 0.700208;

    internal const float FarRangeLimit = 15000.0f;

    internal static bool s_tooManyLodsReported;

    internal static void ApplyToPart(EngineArchetype? parent, EngineArchetype part, LodCallbackData lodData)
    {
        int count = RenderHost.Renderer.LodCount(part);
        if (count == 0)
        {
            return;
        }

        string name = parent?.GetPartName(part) ?? "Root";

        if (count > MaxLods)
        {
            if (!s_tooManyLodsReported)
            {
                s_tooManyLodsReported = true;
                string text = $"number of lods({count}) in mesh exceeded max lods({MaxLods}) for {name}";
                Log.Error($"{text}");
            }
            count = MaxLods;
        }

        uint crc = DacomCrc.Compute(name);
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
            return;
        }

        float nearRange = (float)(lod.Ranges[0] * lodData.Scale * Tan35Degrees);
        int firstLevel = lodData.FirstLevel;
        if (firstLevel > count)
        {
            firstLevel = count;
        }
        float farthest = lod.Ranges[count];
        bool capFarRanges = farthest < FarRangeLimit && Scale * farthest > FarRangeLimit;

        int level;
        for (level = 0; level < firstLevel; level++)
        {
            if (lod.Ranges[level + 1] < 0.0f)
            {
                Log.Warning("top lod specified more than the number of lods in the file???");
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
    }

    public float Apply(EngineArchetype? archetype, LodRanges? source)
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

        if (archetype == null)
        {
            return -1.0f;
        }

        LodCallbackData lodData = new();
        lodData.Lods = this;
        lodData.MaxRange = -1.0f;
        lodData.FirstLevel = s_useMinSpecLod ? MinSpecLod : 0;
        lodData.Scale = Scale;

        if (archetype.IsCompound)
        {
            foreach (ArchetypePart part in archetype.Parts)
            {
                ApplyToPart(archetype, part.Archetype, lodData);
            }
        }
        else
        {
            ApplyToPart(null, archetype, lodData);
        }
        return lodData.MaxRange;
    }
}
