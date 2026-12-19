using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Engine.Scene;

public sealed class Hardpoints : IEngineComponent
{
    private static readonly ComponentSlot<List<Hardpoint>> s_hardpoints = new();

    public void CreateArchetype(EngineArchetype archetype, UtfEntry root)
    {
        if (root.Directory("Hardpoints") is not UtfEntry types)
        {
            return;
        }

        List<Hardpoint>? hardpoints = null;
        foreach (UtfEntry type in types.Children)
        {
            if (!type.IsDirectory)
            {
                Log.Warning($"Hardpoints.CreateArchetype: '{type.Name}' has old hardpoint layout.");
                continue;
            }

            foreach (UtfEntry point in type.Children)
            {
                if (!point.IsDirectory)
                {
                    continue;
                }

                if (hardpoints == null && !archetype.TryGet(s_hardpoints, out hardpoints))
                {
                    hardpoints = [];
                    archetype.Set(s_hardpoints, hardpoints);
                }

                Hardpoint hardpoint = new(PartName.FromName(point.Name));
                hardpoints.Add(hardpoint);

                ref HardpointInfo info = ref hardpoint.Info;
                info.Type = GetJointType(type.Name);

                switch (info.Type)
                {
                    case JointType.Revolute:
                    case JointType.Prismatic:
                        point.Read("Axis", ref info.Axis);
                        point.Read("Min", ref info.Min);
                        point.Read("Max", ref info.Max);
                        point.Read("Position", ref info.Point);
                        point.Read("Orientation", ref info.Orientation);
                        break;
                    case JointType.Fixed:
                        point.Read("Position", ref info.Point);
                        point.Read("Orientation", ref info.Orientation);
                        break;
                    default:
                        Log.Warning("Hardpoint: unknown hardpoint type, probably random garbage");
                        break;
                }
            }
        }
    }

    internal static bool TryGet(EngineArchetype archetype, PartName name, out HardpointInfo info)
    {
        if (archetype.TryGet(s_hardpoints, out List<Hardpoint>? hardpoints))
        {
            foreach (Hardpoint hardpoint in hardpoints)
            {
                if (hardpoint.Crc == name.Crc)
                {
                    info = hardpoint.Info;
                    return true;
                }
            }
        }
        info = default;
        return false;
    }

    internal static IEnumerable<string> NamesOf(EngineArchetype archetype)
    {
        if (archetype.TryGet(s_hardpoints, out List<Hardpoint>? hardpoints))
        {
            foreach (Hardpoint hardpoint in hardpoints)
            {
                yield return hardpoint.Label;
            }
        }
    }

    public HardpointConnectResult Connect(EngineInstance? parent, PartName parentHardpoint, EngineInstance? child, PartName childHardpoint)
    {
        HardpointConnectResult result;

        if (parent is not { IsDestroyed: false } || !parent.Archetype.TryGetHardpoint(parentHardpoint, out HardpointInfo parentInfo))
        {
            result = HardpointConnectResult.ParentHardpointNotFound;
        }
        else if (child is not { IsDestroyed: false } || !child.Archetype.TryGetHardpoint(childHardpoint, out HardpointInfo childInfo))
        {
            result = HardpointConnectResult.ChildHardpointNotFound;
        }
        else
        {
            result = HardpointConnectResult.JointFailed;

            JointInfo joint = new() { Type = childInfo.Type };
            switch (joint.Type)
            {
                case JointType.Fixed:
                    {
                        Matrix3 relative = parentInfo.Orientation * childInfo.Orientation.Transpose();

                        joint.ChildPoint = parentInfo.Point - relative * childInfo.Point;
                        joint.RelativeOrientation = relative;
                    }
                    break;

                case JointType.Revolute:
                case JointType.Prismatic:
                    joint.ParentPoint = parentInfo.Point;
                    joint.ChildPoint = childInfo.Point;
                    joint.RelativeOrientation = parentInfo.Orientation * childInfo.Orientation;
                    joint.Axis = joint.RelativeOrientation * childInfo.Axis;
                    joint.Min0 = childInfo.Min;
                    joint.Max0 = childInfo.Max;
                    break;

                default:
                    break;
            }

            if (parent?.Attach(child, joint) == true)
            {
                result = HardpointConnectResult.Ok;
            }
        }

        return result;
    }

    public void DestroyArchetype(EngineArchetype archetype) => archetype.Clear(s_hardpoints);

    private static JointType GetJointType(string name)
    {
        switch (name)
        {
            case "Fixed":
                return JointType.Fixed;
            case "Revolute":
                return JointType.Revolute;
            case "Prismatic":
                return JointType.Prismatic;
            default:
                Log.Warning("HardPoint: unknown joint type, returning JT_FIXED");
                return JointType.Fixed;
        }
    }

    private sealed class Hardpoint
    {
        public HardpointInfo Info;

        public Hardpoint(PartName name)
        {
            Crc = name.Crc;
            Label = ToLower(name.SafeName);
        }

        public uint Crc { get; }

        public string Label { get; }

        private static string ToLower(string name) =>
            string.Create(name.Length, name, static (span, text) =>
            {
                for (int index = 0; index < text.Length; index++)
                {
                    char character = text[index];
                    span[index] = character is >= 'A' and <= 'Z' ? (char)(character + ('a' - 'A')) : character;
                }
            });
    }
}
