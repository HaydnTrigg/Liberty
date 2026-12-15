using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files.FileSystems;
using Liberty.Platform;

namespace Liberty.Engine.Scene;

public sealed class Hardpoints(SceneEngine engine) : IEngineComponent
{
    private readonly Dictionary<int, List<Hardpoint>> _archetypes = [];
    private SceneEngine Engine { get; } = engine;

    public bool Initialize(SceneEngine sceneEngine) => true;

    public void CreateArchetype(int archetype, FileSystem files)
    {
        List<Hardpoint>? hardpoints = null;

        if (!files.SetCurrentDirectory("Hardpoints"))
        {
            return;
        }

        nint typeSearch = files.FindFirst("*", out FindData typeFound);
        if (typeSearch == FileSystem.InvalidHandle)
        {
            return;
        }

        do
        {
            if (!files.SetCurrentDirectory(typeFound.Name))
            {
                Log.Warning($"Hardpoints.CreateArchetype: '{typeFound.Name}' has old hardpoint layout.");
                continue;
            }

            nint search = files.FindFirst("*.*", out FindData found);
            if (search != FileSystem.InvalidHandle)
            {
                do
                {
                    if (!files.SetCurrentDirectory(found.Name))
                    {
                        continue;
                    }

                    if (hardpoints == null && !_archetypes.TryGetValue(archetype, out hardpoints))
                    {
                        hardpoints = [];
                        _archetypes.Add(archetype, hardpoints);
                    }

                    Hardpoint hardpoint = new(PartName.FromName(found.Name));
                    hardpoints.Add(hardpoint);

                    ref HardpointInfo info = ref hardpoint.Info;
                    info.Type = GetJointType(typeFound.Name);

                    switch (info.Type)
                    {
                        case JointType.Revolute:
                        case JointType.Prismatic:
                            SceneFiles.ReadValue(files, "Axis", ref info.Axis);
                            SceneFiles.ReadValue(files, "Min", ref info.Min);
                            SceneFiles.ReadValue(files, "Max", ref info.Max);
                            SceneFiles.ReadValue(files, "Position", ref info.Point);
                            SceneFiles.ReadValue(files, "Orientation", ref info.Orientation);
                            break;
                        case JointType.Fixed:
                            SceneFiles.ReadValue(files, "Position", ref info.Point);
                            SceneFiles.ReadValue(files, "Orientation", ref info.Orientation);
                            break;
                        default:
                            Log.Warning("Hardpoint: unknown hardpoint type, probably random garbage");
                            break;
                    }

                    files.SetCurrentDirectory("..");
                }
                while (files.FindNext(search, out found));

                files.FindClose(search);
            }

            files.SetCurrentDirectory("..");
        }
        while (files.FindNext(typeSearch, out typeFound));

        files.FindClose(typeSearch);
        files.SetCurrentDirectory("..");
    }

    public bool RetrieveHardpointInfo(int archetype, PartName name, out HardpointInfo info)
    {
        if (_archetypes.TryGetValue(archetype, out List<Hardpoint>? hardpoints))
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

    public void EnumerateHardpoints(Action<string> callback, int archetype)
    {
        if (_archetypes.TryGetValue(archetype, out List<Hardpoint>? hardpoints))
        {
            foreach (Hardpoint hardpoint in hardpoints)
            {
                callback(hardpoint.Label);
            }
        }
    }

    public HardpointConnectResult Connect(int parent, PartName parentHardpoint, int child, PartName childHardpoint)
    {
        SceneEngine scene = Engine;
        int parentArchetype;
        int childArchetype = SceneEngine.InvalidIndex;
        HardpointConnectResult result;

        if ((parentArchetype = scene.GetInstanceArchetype(parent)) == SceneEngine.InvalidIndex ||
            !RetrieveHardpointInfo(parentArchetype, parentHardpoint, out HardpointInfo parentInfo))
        {
            result = HardpointConnectResult.ParentHardpointNotFound;
        }
        else if ((childArchetype = scene.GetInstanceArchetype(child)) == SceneEngine.InvalidIndex ||
            !RetrieveHardpointInfo(childArchetype, childHardpoint, out HardpointInfo childInfo))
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

            if (scene.CreateJoint(parent, child, joint))
            {
                result = HardpointConnectResult.Ok;
            }
        }

        scene.ReleaseArchetype(childArchetype);
        scene.ReleaseArchetype(parentArchetype);

        return result;
    }

    public void DestroyArchetype(int archetype) => _archetypes.Remove(archetype);

    public void CreateInstance(int instance, int archetype)
    {
    }

    public void DestroyInstance(int instance)
    {
    }

    public void UpdateInstance(int instance, float seconds)
    {
    }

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
