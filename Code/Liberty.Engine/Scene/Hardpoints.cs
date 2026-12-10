using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files.FileSystems;
using Liberty.Platform;

namespace Liberty.Engine.Scene;

public struct HardpointInfo
{
    public JointType Type;

    public Vector Point;

    public Matrix3 Orientation;

    public Vector Axis;

    public float Min0;

    public float Max0;
}

public sealed class Hardpoints : IEngineComponent
{
    private readonly Dictionary<int, List<Hardpoint>> archetypes = [];
    private SceneEngine? engine;

    public bool Initialize(SceneEngine sceneEngine)
    {
        engine = sceneEngine;
        return true;
    }

    public bool CreateArchetype(int archetype, FileSystem files)
    {
        List<Hardpoint>? hardpoints = null;

        if (!files.SetCurrentDirectory("Hardpoints"))
        {
            return false;
        }

        nint typeSearch = files.FindFirst("*", out FindData typeFound);
        if (typeSearch == FileSystem.InvalidHandle)
        {
            return false;
        }

        do
        {
            if (!files.SetCurrentDirectory(typeFound.Name))
            {
                Log.Warning($"Hardpoint: create_archetype: '{typeFound.Name}' has old hardpoint layout. If you see this message, mail pbleisch");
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

                    if (hardpoints == null && !archetypes.TryGetValue(archetype, out hardpoints))
                    {
                        hardpoints = [];
                        archetypes.Add(archetype, hardpoints);
                    }

                    Hardpoint hardpoint = new(PartName.Of(found.Name));
                    hardpoints.Add(hardpoint);

                    ref HardpointInfo info = ref hardpoint.Info;
                    info.Type = GetJointType(typeFound.Name);

                    switch (info.Type)
                    {
                        case JointType.Revolute:
                        case JointType.Prismatic:
                            SceneFiles.ReadValue(files, "Axis", ref info.Axis);
                            SceneFiles.ReadValue(files, "Min", ref info.Min0);
                            SceneFiles.ReadValue(files, "Max", ref info.Max0);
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

        return hardpoints != null;
    }

    public bool RetrieveHardpointInfo(int archetype, PartName name, out HardpointInfo info)
    {
        if (archetypes.TryGetValue(archetype, out List<Hardpoint>? hardpoints))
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
        if (archetypes.TryGetValue(archetype, out List<Hardpoint>? hardpoints))
        {
            foreach (Hardpoint hardpoint in hardpoints)
            {
                callback(hardpoint.Label);
            }
        }
    }

    public int Connect(int parent, PartName parentHardpoint, int child, PartName childHardpoint)
    {
        SceneEngine scene = engine!;
        int parentArchetype = SceneEngine.InvalidIndex;
        int childArchetype = SceneEngine.InvalidIndex;
        int result;

        if ((parentArchetype = scene.GetInstanceArchetype(parent)) == SceneEngine.InvalidIndex ||
            !RetrieveHardpointInfo(parentArchetype, parentHardpoint, out HardpointInfo parentInfo))
        {
            result = 1;
        }
        else if ((childArchetype = scene.GetInstanceArchetype(child)) == SceneEngine.InvalidIndex ||
            !RetrieveHardpointInfo(childArchetype, childHardpoint, out HardpointInfo childInfo))
        {
            result = 2;
        }
        else
        {
            result = 3;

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
                    joint.Min0 = childInfo.Min0;
                    joint.Max0 = childInfo.Max0;
                    break;

                default:
                    break;
            }

            if (scene.CreateJoint(parent, child, joint))
            {
                result = 0;
            }
        }

        scene.ReleaseArchetype(childArchetype);
        scene.ReleaseArchetype(parentArchetype);

        return result;
    }

    public void DestroyArchetype(int archetype) => archetypes.Remove(archetype);

    public object? QueryArchetypeInterface(int archetype, string interfaceName) => null;

    public bool CreateInstance(int instance, int archetype) => false;

    public void DestroyInstance(int instance)
    {
    }

    public void UpdateInstance(int instance, float dt)
    {
    }

    public object? QueryInstanceInterface(int instance, string interfaceName) => null;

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
