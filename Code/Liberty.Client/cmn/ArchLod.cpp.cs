
using System.Collections.Generic;
namespace Liberty.Client;
using static Liberty.Client.ArchLod_cpp;

public partial class LodCallbackData
{
    public LodRanges? lods;
    public float maxRange;
    public int topLod;
    public float scale;
}

public partial class LodRanges
{
    public float Apply(int arch, LodRanges? src)
    {
        if (src != null && src != this)
        {
            for (LodRanges? lod = this; lod != null; lod = lod.next)
            {
                int i;
                for (i = 0; i < MAX_LODS && src.ranges[i] >= 0.0f; i++)
                {
                    lod.ranges[i] = src.ranges[i];
                }
                lod.ranges[i] = -1.0f;
            }
        }

        if (arch == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return -1.0f;
        }

        LodCallbackData lodData = new();
        lodData.lods = this;
        lodData.maxRange = -1.0f;
        lodData.topLod = useMinSpecLod ? minSpecLod : 0;
        lodData.scale = lodScale;

        if (EngineHost.Engine.IsArchetypeCompound(arch))
        {
            EngineHost.Engine.EnumerateArchetypeParts(arch, (parent, part) => LodCallback(parent, part, lodData));
        }
        else
        {
            LodCallback(global::Liberty.Engine.Scene.SceneEngine.InvalidIndex, arch, lodData);
        }
        return lodData.maxRange;
    }
}

public static partial class Globals
{
    public static void ArchLod_SetOptions(bool minSpec, float scale)
    {
        useMinSpecLod = minSpec;
        lodScale = scale;
    }

    public static float ArchLod_GetScale()
    {
        return lodScale;
    }

    public static float ArchLod_Apply(int arch, LodRanges? lods, LodRanges? src)
    {
        return lods.Apply(arch, src);
    }

    public static bool ArchLod_ReadValue(INI_Reader ini, ref LodRanges? lod)
    {
        if (ini.is_value("LODranges"))
        {
            if (lod == null)
            {
                lod = new LodRanges();
            }

            int i;
            for (i = 0; !ini.is_value_empty((uint)i) && i < MAX_LODS; i++)
            {
                lod.ranges[i] = ini.get_value_float((uint)i);
            }
            lod.ranges[i] = -1.0f;
            if (i <= 2)
            {
                lod.minSpecLod = 0;
            }
            return true;
        }

        if (ini.is_value("MinSpecLOD"))
        {
            if (lod == null)
            {
                lod = new LodRanges();
            }

            lod.minSpecLod = ini.get_value_int(0);
            return true;
        }

        return false;
    }

    public static bool ArchLod_ReadSection(INI_Reader ini, ref LodRanges? list)
    {
        bool result = false;
        LodRanges? lod = null;

        while (ini.read_value())
        {
            if (ini.is_value("obj"))
            {
                lod = new LodRanges();
                lod.crc = global::Liberty.Engine.Components.DacomCrc.Compute(ini.get_value_string());
            }
            else
            {
                result = ArchLod_ReadValue(ini, ref lod);
            }
        }

        if (lod != null)
        {
            if (!(lod.ranges[0] < 0.0f))
            {
                lod.next = list;
                list = lod;
            }
        }

        return result;
    }

    public static void ArchLod_Free(ref LodRanges? list)
    {
        list = null;
    }

    public static void ArchLod_Copy(ref LodRanges? list, LodRanges? src)
    {
        ArchLod_Free(ref list);

        ref LodRanges? tail = ref list;
        for (; src != null; src = src.next)
        {
            tail = src.Clone();
            tail = ref tail.next;
        }
    }

    public static void ArchLod_SetInstanceLod(int inst, int lod, Dictionary<int, int>? saved)
    {
        int maxLod = 0;

        if (inst != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            maxLod = SetLod(inst, lod, 0, saved);

            for (int child = EngineHost.Engine.GetInstanceChildNext(inst, global::Liberty.Engine.Scene.EngineFlags.None, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
                child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = EngineHost.Engine.GetInstanceChildNext(inst, global::Liberty.Engine.Scene.EngineFlags.None, child))
            {
                int last = SetLod(child, lod, 1, saved);
                if (last > maxLod)
                {
                    maxLod = last;
                }
            }
        }
    }

    public static void ArchLod_RestoreInstanceLods(Dictionary<int, int> saved)
    {
        foreach ((int part, int level) in saved)
        {
            int count = 0;
            RenderHost.Renderer.GetInstanceLodCount(part, out count);
            int last = count > 0 ? count - 1 : 0;
            RenderHost.Renderer.SetInstanceLod(part, level > last ? last : level);
        }
    }
}

internal static partial class ArchLod_cpp
{
    internal static bool useMinSpecLod = false;
    internal static float lodScale = 1.0f;
    internal const double TAN_35_DEGREES = 0.700208;
    internal const float FAR_RANGE_LIMIT = 15000.0f;

    internal static bool LodCallback_reported = false;

    internal static bool LodCallback(int parent, int part, object? user)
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

        if (count > MAX_LODS)
        {
            if (!LodCallback_reported)
            {
                LodCallback_reported = true;
                string text = $"number of lods({count}) in mesh exceeded max lods({MAX_LODS}) for {name}";
                GameLog.Error($"Lancer/cmn/ArchLod.cpp(61) : *** ERROR: {text}");
            }
            count = MAX_LODS;
        }

        uint crc = global::Liberty.Engine.Components.DacomCrc.Compute(name);
        LodCallbackData lodData = (LodCallbackData)user;
        LodRanges? lod;
        for (lod = lodData.lods; lod != null; lod = lod.next)
        {
            if (lod.crc == 0 || crc == lod.crc)
            {
                break;
            }
        }
        if (lod == null)
        {
            return true;
        }

        float nearRange = (float)(lod.ranges[0] * lodData.scale * TAN_35_DEGREES);
        int top = lodData.topLod;
        if (top > count)
        {
            top = count;
        }
        float farthest = lod.ranges[count];
        bool limit = farthest < FAR_RANGE_LIMIT && lodScale * farthest > FAR_RANGE_LIMIT;

        int i;
        for (i = 0; i < top; i++)
        {
            if (lod.ranges[i + 1] < 0.0f)
            {
                GameLog.Warning("Lancer/cmn/ArchLod.cpp(100) : WARNING:General:top lod specified more than the number of lods in the file???");
                break;
            }
            RenderHost.Renderer.SetArchetypeLodRange(part, i, 0.0f, 0.0f);
        }

        if (i < count)
        {
            if (lod.ranges[i] > lodData.maxRange)
            {
                lodData.maxRange = lod.ranges[i];
            }

            for (; i < count && lod.ranges[i + 1] >= 0.0f; i++)
            {
                float range = lod.ranges[i + 1];
                if (limit && range * lodData.scale > FAR_RANGE_LIMIT)
                {
                    range = i + FAR_RANGE_LIMIT;
                }
                float farRange = (float)(TAN_35_DEGREES * range);
                if (range > lodData.maxRange)
                {
                    lodData.maxRange = range;
                }
                RenderHost.Renderer.SetArchetypeLodRange(part, i, nearRange, farRange);
                nearRange = farRange;
            }
        }

        return true;
    }

    internal static int SetLod(int inst, int lod, int extraLevels, Dictionary<int, int>? saved)
    {
        int current;
        if (saved != null && RenderHost.Renderer.GetInstanceLod(inst, out current))
        {
            saved[inst] = current;
        }

        int count = 0;
        RenderHost.Renderer.GetInstanceLodCount(inst, out count);
        int last = count > 0 ? count - 1 : 0;
        RenderHost.Renderer.SetInstanceLod(inst, lod > last + extraLevels ? last + extraLevels : lod);
        return last;
    }
}
