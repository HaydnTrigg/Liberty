
namespace Liberty.Client;
using static Liberty.Client.ArchLod_cpp;

public partial class LodCallbackData
{
    public LodRanges? lods;
    public float maxRange;
    public uint flags;
    public int topLod;
    public float scale;
}

public partial class LodRanges
{
    public float Apply(int arch, LodRanges? src, bool flag)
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

        LodCallbackData data = new();
        data.lods = this;
        data.maxRange = -1.0f;
        data.flags = flag ? global::Liberty.Rendering.Meshes.RenderManager.ArchetypeFlagUnknown0 : 0;
        data.topLod = useMinSpecLod ? minSpecLod : 0;
        data.scale = lodScale;

        if (DALib.Engine.IsArchetypeCompound(arch))
        {
            DALib.Engine.EnumerateArchetypeParts(arch, (parent, part) => LodCallback(parent, part, null, data));
        }
        else
        {
            LodCallback(global::Liberty.Engine.Scene.SceneEngine.InvalidIndex, arch, null, data);
        }
        return data.maxRange;
    }
}

public static partial class Globals
{
    public static void ArchLod_SetOptions(bool minSpec, float scale)
    {
        useMinSpecLod = minSpec;
        lodScale = scale;
    }

    public static bool ArchLod_GetOptions(ref float scale)
    {
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref scale))
        {
            scale = lodScale;
        }
        return useMinSpecLod;
    }

    public static float ArchLod_Apply(int arch, LodRanges? lods, LodRanges? src, bool flag)
    {
        return lods.Apply(arch, src, flag);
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
                lod.crc = global::Liberty.Engine.Components.DacomCrc.Compute(CRuntime.Ansi(ini.get_value_string()));
            }
            else
            {
                result = ArchLod_ReadValue(ini, ref lod);
            }
        }

        if (lod != null)
        {
            if (lod.ranges[0] < 0.0f)
            {
            }
            else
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

    public static int ArchLod_SetInstanceLod(int inst, int lod, StdMap<int, int>? saved)
    {
        int maxLod = 0;

        if (inst != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            maxLod = SetLod(inst, lod, 0, saved);

            for (int child = DALib.Engine.GetInstanceChildNext(inst, global::Liberty.Engine.Scene.EngineFlags.None, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
                child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = DALib.Engine.GetInstanceChildNext(inst, global::Liberty.Engine.Scene.EngineFlags.None, child))
            {
                int last = SetLod(child, lod, 1, saved);
                if (last > maxLod)
                {
                    maxLod = last;
                }
            }
        }

        return maxLod;
    }

    public static void ArchLod_RestoreInstanceLods(int arg0, StdMap<int, int> saved)
    {
        foreach (ref StdPair<int, int> e in saved)
        {
            int part = e.first;
            int level = e.second;
            int count = 0;
            ClientDALib.Renderer.GetInstanceLodCount(part, out count);
            int last = count > 0 ? count - 1 : 0;
            ClientDALib.Renderer.SetInstanceLod(part, level > last ? last : level);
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

    internal static bool LodCallback(int parent, int part, global::Liberty.Engine.Scene.JointInfo? arg2, object? user)
    {
        int count = 0;
        ClientDALib.Renderer.GetArchetypeLodCount(part, out count);
        if (count == 0)
        {
            return true;
        }

        string? name = DALib.Engine.GetArchetypePartName(parent, part);
        if (name == null)
        {
            name = "Root";
        }

        if (count > MAX_LODS)
        {
            if (!LodCallback_reported)
            {
                LodCallback_reported = true;
                string text = CFormat.Sprintf("number of lods(%d) in mesh exceeded max lods(%d) for %s", count, MAX_LODS, name);
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/cmn/ArchLod.cpp", 61, text);
            }
            count = MAX_LODS;
        }

        uint crc = global::Liberty.Engine.Components.DacomCrc.Compute(CRuntime.Ansi(name));
        LodCallbackData data = (LodCallbackData)user;
        LodRanges? lod;
        for (lod = data.lods; lod != null; lod = lod.next)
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

        data.lods.used = true;
        lod.used = true;

        float nearRange = (float)(lod.ranges[0] * data.scale * TAN_35_DEGREES);
        int top = data.topLod;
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
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/cmn/ArchLod.cpp", 100,
                    "top lod specified more than the number of lods in the file???");
                break;
            }
            ClientDALib.Renderer.SetArchetypeLodRange(part, i, 0.0f, 0.0f);
        }

        if (i < count)
        {
            if (lod.ranges[i] > data.maxRange)
            {
                data.maxRange = lod.ranges[i];
            }

            for (; i < count && lod.ranges[i + 1] >= 0.0f; i++)
            {
                float range = lod.ranges[i + 1];
                if (limit && range * data.scale > FAR_RANGE_LIMIT)
                {
                    range = i + FAR_RANGE_LIMIT;
                }
                float farRange = (float)(TAN_35_DEGREES * range);
                if (range > data.maxRange)
                {
                    data.maxRange = range;
                }
                ClientDALib.Renderer.SetArchetypeLodRange(part, i, nearRange, farRange);
                ClientDALib.Renderer.SetArchetypeFlags(part, data.flags);
                nearRange = farRange;
            }
        }

        return true;
    }

    internal static int SetLod(int inst, int lod, int extra, StdMap<int, int>? saved)
    {
        int current;
        if (saved != null && ClientDALib.Renderer.GetInstanceLod(inst, out current))
        {
            saved[inst] = current;
        }

        int count = 0;
        ClientDALib.Renderer.GetInstanceLodCount(inst, out count);
        int last = count > 0 ? count - 1 : 0;
        ClientDALib.Renderer.SetInstanceLod(inst, lod > last + extra ? last + extra : lod);
        return last;
    }
}
