
namespace Liberty.Game.Common;
using static Liberty.Game.Common.SubObjectID_cpp;

public static partial class Globals
{
    public static string? malloc_strcpy(ref string? target, string? text)
    {
        if (text != null)
        {
            target = text;
        }
        else
        {
            target = null;
        }
        return target;
    }

    public static void malloc_strfree(ref string? target)
    {
        if (target != null)
        {
            target = null;
        }
    }

    public static string? malloc_wstrcpy(ref string? target, string? text)
    {
        if (text != null)
        {
            target = text;
        }
        else
        {
            target = null;
        }
        return target;
    }

    public static void malloc_wstrfree(ref string? target)
    {
        if (target != null)
        {
            target = null;
        }
    }

    public static bool strequal(string? a, string? b)
    {
        if (a == null)
        {
            return b == null;
        }
        if (b == null)
        {
            return false;
        }
        return CRuntime.StrCmp(a, b) == 0;
    }
}

public static partial class SubObjectID
{
    public static bool IsArchGroupID(ushort id)
    {
        return id >= FIRST_GROUP_ID && id < FIRST_EQUIP_ID;
    }

    public static bool IsEquipID(ushort id)
    {
        return id >= FIRST_EQUIP_ID && id < END_EQUIP_ID;
    }

    public static bool IsShieldEquipID(ushort id)
    {
        return id >= FIRST_SHIELD_ID && id < END_EQUIP_ID;
    }
}

public static partial class SubObjectID
{
    public partial struct CollGroupIdMaker
    {
        public CollGroupIdMaker()
        {
            lastID = FIRST_GROUP_ID;
        }

        public ushort CreateGroupID()
        {
            return ++lastID;
        }

        public void Reset()
        {
            lastID = FIRST_GROUP_ID;
        }
    }
}

public static partial class SubObjectID
{
    public partial class EquipIdMaker
    {
        public EquipIdMaker()
        {
            lastID = FIRST_EQUIP_ID;
        }

        public ushort CreateEquipID()
        {
            return ++lastID;
        }

        public void Reset()
        {
            lastID = FIRST_EQUIP_ID;
        }
    }
}

public static partial class SubObjectID
{
    public partial struct ShieldIdMaker
    {
        public ShieldIdMaker()
        {
            lastID = FIRST_SHIELD_ID;
        }

        public ushort CreateShieldID()
        {
            return ++lastID;
        }

        public void Reset()
        {
            lastID = FIRST_SHIELD_ID;
        }
    }
}

public partial class HardpointSummary
{
    public HardpointSummary()
    {
        clear();
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public void clear()
    {
        count = 0;
        names = null;
        infos = null;
        instances = null;
        fillInstance = -1;
        fillArchetype = -1;
        fillIndex = 0;
    }

    public void destroy()
    {
        for (int i = 0; i < count; i++)
        {
            malloc_strfree(ref names[i]);
        }
        names = null;
        infos = null;
        instances = null;
        clear();
    }

    public int get_count()
    {
        return count;
    }

    public string? get_name(int index)
    {
        return names[index];
    }

    public global::Liberty.Engine.Scene.HardpointInfo get_info(int index)
    {
        return infos[index];
    }

    public int get_instance(int index)
    {
        return instances[index];
    }

    public int find_name(string? name)
    {
        int index = -1;
        for (int i = 0; i < count; i++)
        {
            if (CRuntime.StrICmp(names[i], name) == 0)
            {
                index = i;
            }
        }
        return index;
    }

    public int find_name_instance(string? name)
    {
        int index = find_name(name);
        if (index != -1)
        {
            return instances[index];
        }
        return -1;
    }

    public global::Liberty.Engine.Scene.HardpointInfo? get_info_by_name(string? name)
    {
        global::Liberty.Engine.Scene.HardpointInfo? info = null;
        for (int i = 0; i < count; i++)
        {
            if (CRuntime.StrICmp(names[i], name) == 0)
            {
                info = infos[i];
            }
        }
        return info;
    }

    private static void hardpoint_callback1(string? arg0, object? context)
    {
        ((HardpointSummary)context).count++;
    }

    private static void count_hardpoints_callback(int instance, object? context)
    {
        int archetype = DALib.Engine.GetInstanceArchetype(instance);
        DALib.Hardpoint.EnumerateHardpoints(name => hardpoint_callback1(name, context), archetype);
        DALib.Engine.ReleaseArchetype(archetype);
    }

    private void count_hardpoints(int instance)
    {
        count = 0;
        CompoundInstanceAnalyze(instance, count_hardpoints_callback, this);
    }

    private static void hardpoint_callback2(string? name, object? context)
    {
        HardpointSummary summary = (HardpointSummary)context;

        malloc_strcpy(ref summary.names[summary.fillIndex], name);

        if (DALib.Hardpoint.RetrieveHardpointInfo(summary.fillArchetype, global::Liberty.Engine.Scene.PartName.Of(name), out global::Liberty.Engine.Scene.HardpointInfo info))
        {
            summary.infos[summary.fillIndex] = info;
        }
        summary.instances[summary.fillIndex] = summary.fillInstance;
        summary.fillIndex++;
    }

    private static void fill_hardpoints_callback(int instance, object? context)
    {
        HardpointSummary summary = (HardpointSummary)context;
        int archetype = DALib.Engine.GetInstanceArchetype(instance);

        summary.fillInstance = instance;
        summary.fillArchetype = archetype;
        DALib.Hardpoint.EnumerateHardpoints(name => hardpoint_callback2(name, summary), archetype);
        DALib.Engine.ReleaseArchetype(archetype);
    }

    private void fill_hardpoints(int instance)
    {
        fillIndex = 0;
        CompoundInstanceAnalyze(instance, fill_hardpoints_callback, this);
    }

    public int analyze_instance(int instance)
    {
        destroy();
        if (instance != -1)
        {
            count_hardpoints(instance);
            names = new string?[count];
            infos = new global::Liberty.Engine.Scene.HardpointInfo[count];
            instances = new int[count];
            for (int i = 0; i < count; i++)
            {
                names[i] = null;
                instances[i] = -1;
            }
            fill_hardpoints(instance);
        }
        fillIndex = 0;
        fillInstance = -1;
        fillArchetype = -1;
        return count;
    }

    public void expire_instance()
    {
        for (int i = 0; i < count; i++)
        {
            instances[i] = -1;
        }
    }
}

internal static partial class SubObjectID_cpp
{
    internal const ushort FIRST_GROUP_ID = 0x0003;
    internal const ushort FIRST_EQUIP_ID = 0x0021;
    internal const ushort FIRST_SHIELD_ID = 0xFFF0;
    internal const ushort END_EQUIP_ID = 0xFFFF;
}
