using System;
using System.Collections.Generic;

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
            instance = EngineHost.Engine.GetInstanceParent(instance);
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
        return (CObject?)EngineHost.Engine.GetUserObject(GetRoot(instance));
    }

    public static int GetRoot(int instance)
    {
        for (;;)
        {
            int parent = EngineHost.Engine.GetInstanceParent(instance);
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
        for (int child = EngineHost.Engine.GetInstanceChildNext(parent, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1 && found == -1;
            child = EngineHost.Engine.GetInstanceChildNext(parent, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            string? partName = EngineHost.Engine.GetInstancePartName(child).Name;
            if (partName == null)
            {
                partName = "";
            }
            if (string.Equals(partName, name, StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }
            found = FindChild(child, name);
        }
        return found;
    }

    public static bool JointEnumCallback(int child, object? context)
    {
        ArchetypeJoint record = new();
        record.child = child;
        ((List<ArchetypeJoint>)context!).Add(record);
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
        Transform world = EngineHost.Engine.GetTransform(instance) * new Transform(info.Orientation, info.Point);
        info.Point = world.Translation;
        info.Orientation = world.Orientation;
    }

    public static void HardpointToObject(int instance, ref global::Liberty.Engine.Scene.HardpointInfo info)
    {
        Transform local = EngineHost.Engine.GetTransform(instance).Inverse() * new Transform(info.Orientation, info.Point);
        info.Point = local.Translation;
        info.Orientation = local.Orientation;
    }

    public static bool HardpointPositionA(int archetype, string? name, ref Vector position, ref Matrix3 orientation)
    {
        if (EngineHost.Engine.IsArchetypeCompound(archetype))
        {
            List<ArchetypeJoint> joints = [];
            EngineHost.Engine.EnumerateArchetypeParts(archetype, (parent, child) => JointEnumCallback(child, joints));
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
        if (!EngineHost.Hardpoint.RetrieveHardpointInfo(archetype, global::Liberty.Engine.Scene.PartName.Of(name), out info))
        {
            return false;
        }
        position = info.Point;
        orientation = info.Orientation;
        return true;
    }

    public static bool HardpointPositionA(int archetype, string? name, ref Vector position)
    {
        Matrix3 orientation = default;
        return HardpointPositionA(archetype, name, ref position, ref orientation);
    }

    public static bool HardpointPosition(int instance, string? name, ref Vector position, ref Matrix3 orientation)
    {
        int found = 0;
        global::Liberty.Engine.Scene.HardpointInfo info = default;
        if (!FindHardpointBelow(instance, name, ref found, ref info))
        {
            return false;
        }

        Vector foundPosition = EngineHost.Engine.GetPosition(found);
        Matrix3 foundOrientation = EngineHost.Engine.GetOrientation(found);
        position = foundOrientation * info.Point + foundPosition;
        orientation = foundOrientation * info.Orientation;
        return true;
    }

    public static bool HardpointPosition(int instance, string? name, ref Vector position)
    {
        Matrix3 orientation = default;
        return HardpointPosition(instance, name, ref position, ref orientation);
    }
}

internal static partial class Hierarchy_cpp
{
    public partial class ArchetypeJoint
    {
        public int child;
    }

    internal static bool FindHardpointBelow(int instance, string? name, ref int found, ref global::Liberty.Engine.Scene.HardpointInfo info)
    {
        int archetype = EngineHost.Engine.GetInstanceArchetype(instance);
        if (archetype == -1)
        {
            return false;
        }
        global::Liberty.Engine.Scene.HardpointInfo retrieved;
        bool result = EngineHost.Hardpoint.RetrieveHardpointInfo(archetype, global::Liberty.Engine.Scene.PartName.Of(name), out retrieved);
        if (result)
        {
            info = retrieved;
        }
        EngineHost.Engine.ReleaseArchetype(archetype);
        if (result)
        {
            found = instance;
            return true;
        }

        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            if (FindHardpointBelow(child, name, ref found, ref info))
            {
                return true;
            }
        }
        return false;
    }
}
