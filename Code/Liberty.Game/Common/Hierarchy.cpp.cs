
namespace Liberty.Game.Common;
using static Liberty.Game.Common.Hierarchy_cpp;

public static partial class Hierarchy
{
    public static int GetDepth(int ancestor, int instance)
    {
        int depth = 0;
        while (instance != -1)
        {
            if (instance == ancestor)
            {
                return depth;
            }
            depth++;
            instance = DALib.Engine.GetInstanceParent(instance);
        }
        return -1;
    }
}

public static partial class Globals
{
    public static CObject? GetRoot(CObject? @object)
    {
        int instance = @object!.get_index();
        if (instance == -1)
        {
            return @object;
        }
        return (CObject?)DALib.Engine.GetUserObject(GetRoot(instance));
    }

    public static int GetRoot(int instance)
    {
        for (;;)
        {
            int parent = DALib.Engine.GetInstanceParent(instance);
            if (parent == -1)
            {
                return instance;
            }
            instance = parent;
        }
    }

    public static bool IsDescendant(int ancestor, int instance)
    {
        return Hierarchy.GetDepth(ancestor, instance) != -1;
    }

    public static int FindChild(int parent, string? name)
    {
        int found = -1;
        for (int child = DALib.Engine.GetInstanceChildNext(parent, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1 && found == -1;
            child = DALib.Engine.GetInstanceChildNext(parent, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            string? partName = DALib.Engine.GetInstancePartName(child).Name;
            if (partName == null)
            {
                partName = "";
            }
            if (CRuntime.StrICmp(partName, name) == 0)
            {
                return child;
            }
            found = FindChild(child, name);
        }
        return found;
    }

    public static bool JointEnumCallback(int parent, int child, global::Liberty.Engine.Scene.JointInfo? joint, object? context)
    {
        ArchetypeJoint record = new();
        record.parent = parent;
        record.child = child;
        if (joint != null)
        {
            record.joint = joint.Value;
        }
        else
        {
            record.joint = default;
        }
        ((StdList<ArchetypeJoint>)context!).push_back(record);
        return true;
    }

    public static bool FindHardpoint(int instance, string? name, ref int found)
    {
        global::Liberty.Engine.Scene.HardpointInfo info = default;
        return FindHardpointBelow(instance, name, ref found, ref info);
    }

    public static bool FindHardpoint_PS(int instance, string? name, ref int found, ref global::Liberty.Engine.Scene.HardpointInfo info)
    {
        if (!FindHardpointBelow(instance, name, ref found, ref info))
        {
            return false;
        }
        if (instance != found)
        {
            HardpointToWorld(found, ref info);
            HardpointToObject(instance, ref info);
        }
        return true;
    }

    public static bool FindHardpoint_OS(int instance, string? name, ref int found, ref global::Liberty.Engine.Scene.HardpointInfo info)
    {
        return FindHardpointBelow(instance, name, ref found, ref info);
    }

    public static void HardpointToWorld(int instance, ref global::Liberty.Engine.Scene.HardpointInfo info)
    {
        Transform world = DALib.Engine.GetTransform(instance) * new Transform(info.Orientation, info.Point);
        info.Point = world.Translation;
        info.Orientation = world.Orientation;
    }

    public static void HardpointToObject(int instance, ref global::Liberty.Engine.Scene.HardpointInfo info)
    {
        Transform local = DALib.Engine.GetTransform(instance).Inverse() * new Transform(info.Orientation, info.Point);
        info.Point = local.Translation;
        info.Orientation = local.Orientation;
    }

    public static bool HardpointPositionA(int archetype, string? name, ref Vector position, ref Matrix3 orientation)
    {
        if (DALib.Engine.IsArchetypeCompound(archetype))
        {
            StdList<ArchetypeJoint> joints = new();
            DALib.Engine.EnumerateArchetypeParts(archetype, (parent, child) => JointEnumCallback(parent, child, null, joints));
            foreach (ArchetypeJoint joint in joints)
            {
                if (HardpointPositionA(joint.child, name, ref position, ref orientation))
                {
                    return true;
                }
            }
            return false;
        }

        global::Liberty.Engine.Scene.HardpointInfo info;
        if (!DALib.Hardpoint.RetrieveHardpointInfo(archetype, global::Liberty.Engine.Scene.PartName.Of(name), out info))
        {
            return false;
        }
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref position))
        {
            position = info.Point;
        }
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref orientation))
        {
            orientation = info.Orientation;
        }
        return true;
    }

    public static bool HardpointPosition(int instance, string? name, ref Vector position, ref Matrix3 orientation)
    {
        int found = 0;
        global::Liberty.Engine.Scene.HardpointInfo info = default;
        if (!FindHardpointBelow(instance, name, ref found, ref info))
        {
            return false;
        }

        Vector foundPosition = DALib.Engine.GetPosition(found);
        Matrix3 foundOrientation = DALib.Engine.GetOrientation(found);
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref position))
        {
            position = foundOrientation * info.Point + foundPosition;
        }
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref orientation))
        {
            orientation = foundOrientation * info.Orientation;
        }
        return true;
    }

    public static int NumHardpoints(int instance, bool recurse)
    {
        int count = 0;
        CountHardpoints(instance, ref count);
        if (recurse)
        {
            for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, -1);
                child != -1; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, child))
            {
                CountHardpoints(child, ref count);
            }
        }
        return count;
    }
}

internal static partial class Hierarchy_cpp
{
    public partial class ArchetypeJoint
    {
        public int parent;
        public int child;
        public global::Liberty.Engine.Scene.JointInfo joint;

        public void Zero()
        {
            parent = 0;
            child = 0;
            joint = default;
        }
    }

    internal static bool FindHardpointBelow(int instance, string? name, ref int found, ref global::Liberty.Engine.Scene.HardpointInfo info)
    {
        int archetype = DALib.Engine.GetInstanceArchetype(instance);
        if (archetype == -1)
        {
            return false;
        }
        global::Liberty.Engine.Scene.HardpointInfo retrieved;
        bool result = DALib.Hardpoint.RetrieveHardpointInfo(archetype, global::Liberty.Engine.Scene.PartName.Of(name), out retrieved);
        if (result)
        {
            info = retrieved;
        }
        DALib.Engine.ReleaseArchetype(archetype);
        if (result)
        {
            found = instance;
            return true;
        }

        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            if (FindHardpointBelow(child, name, ref found, ref info))
            {
                return true;
            }
        }
        return false;
    }

    internal static void CountHardpoint(string? arg0, ref int count)
    {
        ++count;
    }

    internal static void CountHardpoints(int instance, ref int count)
    {
        int archetype = DALib.Engine.GetInstanceArchetype(instance);
        DALib.Engine.ReleaseArchetype(archetype);
        int counted = count;
        DALib.Hardpoint.EnumerateHardpoints(name => CountHardpoint(name, ref counted), archetype);
        count = counted;
    }
}
