using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public static class Hierarchy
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

    public static GameObject? GetRoot(GameObject? @object)
    {
        int instance = @object!.GetIndex();
        if (instance == -1)
        {
            return @object;
        }
        return (GameObject?)EngineHost.Engine.GetUserObject(GetRoot(instance));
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

    public static bool CollectJoint(int child, object? context)
    {
        ArchetypeJoint record = new();
        record.Child = child;
        ((List<ArchetypeJoint>)context!).Add(record);
        return true;
    }

    public static bool FindHardpoint(int instance, string? name, ref int found)
    {
        global::Liberty.Engine.Scene.HardpointInfo hardpoint = default;
        return FindHardpointBelow(instance, name, ref found, ref hardpoint);
    }

    public static bool FindHardpointInParentSpace(int instance, string? name, ref int found, ref global::Liberty.Engine.Scene.HardpointInfo hardpoint)
    {
        if (!FindHardpointBelow(instance, name, ref found, ref hardpoint))
        {
            return false;
        }
        if (instance != found)
        {
            HardpointToWorld(found, ref hardpoint);
            HardpointToObject(instance, ref hardpoint);
        }
        return true;
    }

    public static bool FindHardpointInObjectSpace(int instance, string? name, ref int found, ref global::Liberty.Engine.Scene.HardpointInfo hardpoint)
    {
        return FindHardpointBelow(instance, name, ref found, ref hardpoint);
    }

    public static void HardpointToWorld(int instance, ref global::Liberty.Engine.Scene.HardpointInfo hardpoint)
    {
        Transform world = EngineHost.Engine.GetTransform(instance) * new Transform(hardpoint.Orientation, hardpoint.Point);
        hardpoint.Point = world.Translation;
        hardpoint.Orientation = world.Orientation;
    }

    public static void HardpointToObject(int instance, ref global::Liberty.Engine.Scene.HardpointInfo hardpoint)
    {
        Transform local = EngineHost.Engine.GetTransform(instance).Inverse() * new Transform(hardpoint.Orientation, hardpoint.Point);
        hardpoint.Point = local.Translation;
        hardpoint.Orientation = local.Orientation;
    }

    public static bool ArchetypeHardpointPosition(int archetype, string? name, ref Vector position, ref Matrix3 orientation)
    {
        if (EngineHost.Engine.IsArchetypeCompound(archetype))
        {
            List<ArchetypeJoint> joints = [];
            EngineHost.Engine.EnumerateArchetypeParts(archetype, (parent, child) => Hierarchy.CollectJoint(child, joints));
            foreach (ArchetypeJoint joint in joints)
            {
                if (ArchetypeHardpointPosition(joint.Child, name, ref position, ref orientation))
                {
                    return true;
                }
            }
            return false;
        }

        global::Liberty.Engine.Scene.HardpointInfo hardpoint;
        if (!EngineHost.Hardpoint.RetrieveHardpointInfo(archetype, global::Liberty.Engine.Scene.PartName.FromName(name), out hardpoint))
        {
            return false;
        }
        position = hardpoint.Point;
        orientation = hardpoint.Orientation;
        return true;
    }

    public static bool ArchetypeHardpointPosition(int archetype, string? name, ref Vector position)
    {
        Matrix3 orientation = default;
        return Hierarchy.ArchetypeHardpointPosition(archetype, name, ref position, ref orientation);
    }

    public static bool HardpointPosition(int instance, string? name, ref Vector position, ref Matrix3 orientation)
    {
        int found = 0;
        global::Liberty.Engine.Scene.HardpointInfo hardpoint = default;
        if (!FindHardpointBelow(instance, name, ref found, ref hardpoint))
        {
            return false;
        }

        Vector foundPosition = EngineHost.Engine.GetPosition(found);
        Matrix3 foundOrientation = EngineHost.Engine.GetOrientation(found);
        position = foundOrientation * hardpoint.Point + foundPosition;
        orientation = foundOrientation * hardpoint.Orientation;
        return true;
    }

    public static bool HardpointPosition(int instance, string? name, ref Vector position)
    {
        Matrix3 orientation = default;
        return Hierarchy.HardpointPosition(instance, name, ref position, ref orientation);
    }

    internal class ArchetypeJoint
    {
        public int Child;
    }

    internal static bool FindHardpointBelow(int instance, string? name, ref int found, ref global::Liberty.Engine.Scene.HardpointInfo hardpoint)
    {
        int archetype = EngineHost.Engine.GetInstanceArchetype(instance);
        if (archetype == -1)
        {
            return false;
        }
        global::Liberty.Engine.Scene.HardpointInfo retrieved;
        bool result = EngineHost.Hardpoint.RetrieveHardpointInfo(archetype, global::Liberty.Engine.Scene.PartName.FromName(name), out retrieved);
        if (result)
        {
            hardpoint = retrieved;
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
            if (FindHardpointBelow(child, name, ref found, ref hardpoint))
            {
                return true;
            }
        }
        return false;
    }
}
