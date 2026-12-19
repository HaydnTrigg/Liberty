using System;
using System.Collections.Generic;
using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public static class Hierarchy
{
    public static int GetDepth(EngineInstance? ancestor, EngineInstance? instance)
    {
        int depth = 0;
        while (instance != null)
        {
            if (instance == ancestor)
            {
                return depth;
            }
            depth++;
            instance = instance.Parent;
        }
        return -1;
    }

    public static GameObject? GetRoot(GameObject @object)
    {
        EngineInstance? instance = @object.Instance;
        if (instance == null)
        {
            return @object;
        }
        return instance.Root.Owner;
    }

    public static GameObject RequireObject(EngineInstance? instance)
    {
        return instance?.Owner ?? throw new InvalidOperationException("The engine instance has no game object.");
    }

    public static JointInfo RequireJoint(EngineInstance? instance)
    {
        return instance?.JointInfo ?? throw new InvalidOperationException("The engine instance has no joint.");
    }

    public static bool IsDescendant(EngineInstance? ancestor, EngineInstance? instance)
    {
        return Hierarchy.GetDepth(ancestor, instance) != -1;
    }

    public static EngineInstance? FindChild(EngineInstance? parent, string? name)
    {
        if (parent == null)
        {
            return null;
        }
        foreach (EngineInstance child in parent.Children)
        {
            string? partName = child.PartName.Name;
            if (partName == null)
            {
                partName = "";
            }
            if (string.Equals(partName, name, StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }
            EngineInstance? found = FindChild(child, name);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }

    public static bool FindHardpoint(EngineInstance? instance, string? name, ref EngineInstance? found)
    {
        HardpointInfo hardpoint = default;
        return FindHardpointBelow(instance, name, ref found, ref hardpoint);
    }

    public static bool FindHardpointInParentSpace(EngineInstance? instance, string? name, ref EngineInstance? found, ref HardpointInfo hardpoint)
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

    public static bool FindHardpointInObjectSpace(EngineInstance? instance, string? name, ref EngineInstance? found, ref HardpointInfo hardpoint)
    {
        return FindHardpointBelow(instance, name, ref found, ref hardpoint);
    }

    public static void HardpointToWorld(EngineInstance? instance, ref HardpointInfo hardpoint)
    {
        Transform world = (instance?.Transform ?? Transform.Identity) * new Transform(hardpoint.Orientation, hardpoint.Point);
        hardpoint.Point = world.Translation;
        hardpoint.Orientation = world.Orientation;
    }

    public static void HardpointToObject(EngineInstance? instance, ref HardpointInfo hardpoint)
    {
        Transform local = (instance?.Transform ?? Transform.Identity).Inverse() * new Transform(hardpoint.Orientation, hardpoint.Point);
        hardpoint.Point = local.Translation;
        hardpoint.Orientation = local.Orientation;
    }

    public static bool ArchetypeHardpointPosition(EngineArchetype? archetype, string? name, ref Vector position, ref Matrix3 orientation)
    {
        if (archetype is { IsCompound: true })
        {
            foreach (ArchetypePart part in archetype.Parts)
            {
                if (ArchetypeHardpointPosition(part.Archetype, name, ref position, ref orientation))
                {
                    return true;
                }
            }
            return false;
        }

        HardpointInfo hardpoint;
        if (archetype == null || !archetype.TryGetHardpoint(PartName.FromName(name), out hardpoint))
        {
            return false;
        }
        position = hardpoint.Point;
        orientation = hardpoint.Orientation;
        return true;
    }

    public static bool ArchetypeHardpointPosition(EngineArchetype? archetype, string? name, ref Vector position)
    {
        Matrix3 orientation = default;
        return Hierarchy.ArchetypeHardpointPosition(archetype, name, ref position, ref orientation);
    }

    public static bool HardpointPosition(EngineInstance? instance, string? name, ref Vector position, ref Matrix3 orientation)
    {
        EngineInstance? found = null;
        HardpointInfo hardpoint = default;
        if (!FindHardpointBelow(instance, name, ref found, ref hardpoint) || found == null)
        {
            return false;
        }

        Vector foundPosition = found.Position;
        Matrix3 foundOrientation = found.Orientation;
        position = foundOrientation * hardpoint.Point + foundPosition;
        orientation = foundOrientation * hardpoint.Orientation;
        return true;
    }

    public static bool HardpointPosition(EngineInstance? instance, string? name, ref Vector position)
    {
        Matrix3 orientation = default;
        return Hierarchy.HardpointPosition(instance, name, ref position, ref orientation);
    }

    internal static bool FindHardpointBelow(EngineInstance? instance, string? name, ref EngineInstance? found, ref HardpointInfo hardpoint)
    {
        if (instance == null)
        {
            return false;
        }
        if (instance.Archetype.TryGetHardpoint(PartName.FromName(name), out HardpointInfo retrieved))
        {
            hardpoint = retrieved;
            found = instance;
            return true;
        }

        foreach (EngineInstance child in instance.Children)
        {
            if (FindHardpointBelow(child, name, ref found, ref hardpoint))
            {
                return true;
            }
        }
        return false;
    }
}
