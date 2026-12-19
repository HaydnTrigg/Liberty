using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene.Animation;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Engine.Scene;

public sealed class SceneEngine
{
    private const int PartNameMax = 64;

    private const int FixSize = PartNameMax * 2 + 12 + 36;
    private const int RevSize = PartNameMax * 2 + 12 + 12 + 36 + 12 + 8;
    private const int CylSize = PartNameMax * 2 + 12 + 12 + 36 + 12 + 16;
    private const int SphereSize = PartNameMax * 2 + 12 + 12 + 36 + 24;

    private static int s_anonymousNameCounter;

    private readonly Dictionary<uint, EngineArchetype> _archetypeNames = [];
    private readonly List<IEngineComponent> _components = [];
    private int _nextArchetypeId = 1;
    private int _nextInstanceId = 1;

    public SceneEngine()
    {
        Hardpoints = new();
        _components.Add(Hardpoints);
    }

    public AnimationComponent Animation { get; } = new();

    public Hardpoints Hardpoints { get; }

    public UtfEntry? SearchPath { get; set; }

    public void AddComponent(IEngineComponent component) => _components.Add(component);

    private EngineArchetype? FindLoaded(PartName name) =>
        name.Crc != 0 && _archetypeNames.TryGetValue(name.Crc, out EngineArchetype? found) ? found : null;

    public ArchetypeLease AllocateArchetype(PartName name) => new(this, Allocate(name));

    private EngineArchetype Allocate(PartName name)
    {
        if (name.Crc == 0)
        {
            string anonymous;
            do
            {
                anonymous = $"anonymous-{s_anonymousNameCounter++}";
            }
            while (FindLoaded(PartName.FromName(anonymous)) != null);

            name = PartName.FromName(anonymous);
        }

        EngineArchetype archetype = new(_nextArchetypeId++, name);

        _archetypeNames.TryAdd(name.Crc, archetype);

        archetype.AddReference();

        return archetype;
    }

    public ArchetypeLease? CreateArchetype(PartName name, UtfEntry? root) => Load(name, root) is EngineArchetype loaded ? new(this, loaded) : null;

    private EngineArchetype? Load(PartName name, UtfEntry? root)
    {
        if (name.Crc == 0)
        {
            return null;
        }

        if (FindLoaded(name) is EngineArchetype existing)
        {
            existing.AddReference();
            return existing;
        }

        if (root is not UtfEntry files)
        {
            return null;
        }

        EngineArchetype archetype = Allocate(name);

        if (files.Directory("Cmpnd") is UtfEntry compound)
        {
            CreateCompoundArchetype(archetype, compound, files);
        }
        else
        {
            foreach (IEngineComponent component in _components)
            {
                component.CreateArchetype(archetype, files);
            }
        }

        return archetype;
    }

    public ArchetypeLease Lease(EngineArchetype archetype)
    {
        archetype.AddReference();
        return new(this, archetype);
    }

    internal void ReleaseArchetype(EngineArchetype archetype)
    {
        if (archetype.IsFreed || archetype.ReleaseReference(this) != 0)
        {
            return;
        }

        foreach (IEngineComponent component in _components)
        {
            component.DestroyArchetype(archetype);
        }

        if (!_archetypeNames.Remove(archetype.Crc))
        {
            Log.Error($"Failed to find {archetype.Name} in archetype name map");
        }

        archetype.IsFreed = true;
    }

    public ArchetypeLease? FindArchetype(PartName name) => FindLoaded(name) is EngineArchetype found ? Lease(found) : null;

    private void AddCompoundArchetypePart(EngineArchetype compound, UtfEntry? names, UtfEntry partFiles)
    {
        if (CreateCompoundArchetypePart(names, partFiles) is ArchetypePart part)
        {
            compound.Parts.Add(part);
        }
        else
        {
            Log.Warning("SceneEngine.CreateCompoundArchetype: unable to create part archetype, ignoring...");
        }
    }

    private ArchetypePart? CreateCompoundArchetypePart(UtfEntry? names, UtfEntry partFiles)
    {
        string? partName = names?.ReadString("Object name", PartNameMax);
        string? fileName = names?.ReadString("File name", PartNameMax);
        if (partName == null || fileName == null)
        {
            return null;
        }

        EngineArchetype? loaded;
        bool fullPath = (fileName.Length > 1 && fileName[1] == ':') || fileName.StartsWith(@"\\", StringComparison.Ordinal);
        if (partFiles.Child(fileName) is UtfEntry embedded)
        {
            loaded = Load(PartName.FromName(fileName), embedded.OpenDirectory());
        }
        else if (SearchPath is UtfEntry search && !fullPath)
        {
            loaded = search.Child(fileName) is UtfEntry found ? Load(PartName.FromName(fileName), found.OpenDirectory()) : null;
        }
        else
        {
            using UtfArchive? archive = UtfArchive.Open(fileName);
            loaded = archive != null ? Load(PartName.FromName(fileName), archive.Root) : null;
        }
        return loaded != null ? new ArchetypePart(partName, loaded) : null;
    }

    private void CreateCompoundArchetype(EngineArchetype compound, UtfEntry compoundDirectory, UtfEntry partFiles)
    {
        AddCompoundArchetypePart(compound, compoundDirectory.Directory("Root"), partFiles);
        foreach (UtfEntry entry in compoundDirectory.Children)
        {
            if (entry.Name.StartsWith("Part", StringComparison.OrdinalIgnoreCase))
            {
                AddCompoundArchetypePart(compound, entry, partFiles);
            }
        }

        if (compoundDirectory.Directory("Cons") is not UtfEntry constraints)
        {
            return;
        }

        byte[] record = new byte[CylSize];
        foreach (UtfEntry file in constraints.Children)
        {
            if (file.Name.StartsWith('.') || file.IsDirectory)
            {
                continue;
            }

            uint fileSize = file.Size;

            JointType type = JointInfo.GetTypeFromName(file.Name);
            int recordSize = type switch
            {
                JointType.Fixed or JointType.Translational or JointType.Loose => FixSize,
                JointType.Prismatic or JointType.Revolute => RevSize,
                JointType.Cylindrical => CylSize,
                JointType.Spherical => SphereSize,
                _ => 0,
            };
            if (recordSize == 0)
            {
                Log.Warning("Engine: unknown joint type, probably random garbage");
            }

            uint jointCount = recordSize != 0 ? fileSize / (uint)recordSize : 0;

            for (uint joint = 0; joint < jointCount; joint++)
            {
                Span<byte> bytes = record.AsSpan(0, recordSize);
                if (file.Read(bytes, joint * (long)recordSize) != recordSize)
                {
                    continue;
                }

                string parentName = UtfEntry.CString(record);
                string childName = UtfEntry.CString(record.AsSpan(PartNameMax));

                ArchetypePart? parent = compound.GetPart(PartName.FromName(parentName));
                ArchetypePart? child = compound.GetPart(PartName.FromName(childName));

                if (parent == null || child == null)
                {
                    Log.Warning($"Joint {parentName}<->{childName} not found!");
                    continue;
                }

                compound.Joints.Add(new ArchetypeJoint(parent, child, ReadJoint(type, bytes[(PartNameMax * 2)..])));
            }
        }
    }

    private static JointInfo ReadJoint(JointType type, ReadOnlySpan<byte> record)
    {
        JointInfo info = new() { Type = type };

        switch (type)
        {
            case JointType.Loose:
            case JointType.Translational:
            case JointType.Fixed:
                info.ChildPoint = ReadVector(record, 0);
                info.RelativeOrientation = ReadMatrix(record, 12);
                break;

            case JointType.Prismatic:
            case JointType.Revolute:
                info.ParentPoint = ReadVector(record, 0);
                info.ChildPoint = ReadVector(record, 12);
                info.RelativeOrientation = ReadMatrix(record, 24);
                info.Axis = ReadVector(record, 60);
                info.Min0 = ReadFloat(record, 72);
                info.Max0 = ReadFloat(record, 76);
                break;

            case JointType.Cylindrical:
                info.ParentPoint = ReadVector(record, 0);
                info.ChildPoint = ReadVector(record, 12);
                info.RelativeOrientation = ReadMatrix(record, 24);
                info.Axis = ReadVector(record, 60);
                info.Min0 = ReadFloat(record, 72);
                info.Max0 = ReadFloat(record, 76);
                info.Min1 = ReadFloat(record, 80);
                info.Max1 = ReadFloat(record, 84);
                break;

            case JointType.Spherical:
                info.ParentPoint = ReadVector(record, 0);
                info.ChildPoint = ReadVector(record, 12);
                info.RelativeOrientation = ReadMatrix(record, 24);
                info.Min0 = ReadFloat(record, 60);
                info.Max0 = ReadFloat(record, 64);
                info.Min1 = ReadFloat(record, 68);
                info.Max1 = ReadFloat(record, 72);
                info.Min2 = ReadFloat(record, 76);
                info.Max2 = ReadFloat(record, 80);
                break;

            default:
                break;
        }
        return info;
    }

    private static float ReadFloat(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadSingleLittleEndian(bytes[offset..]);

    private static Vector ReadVector(ReadOnlySpan<byte> bytes, int offset) =>
        new(ReadFloat(bytes, offset), ReadFloat(bytes, offset + 4), ReadFloat(bytes, offset + 8));

    private static Matrix3 ReadMatrix(ReadOnlySpan<byte> bytes, int offset)
    {
        Span<float> floats = new float[Matrix3.FloatCount];
        for (int index = 0; index < Matrix3.FloatCount; index++)
        {
            floats[index] = ReadFloat(bytes, offset + index * 4);
        }
        return Matrix3.From(floats);
    }

    public EngineInstance? CreateInstance(EngineArchetype? archetype, IInstanceHandler? handler)
    {
        if (archetype is not { IsFreed: false })
        {
            return null;
        }

        if (archetype.IsCompound)
        {
            EngineInstance? root = CreateCompoundInstance(archetype, handler);
            root?.Handler.CreateInstance();
            return root;
        }

        archetype.AddReference();

        EngineInstance created = new(this, _nextInstanceId++, archetype, handler ?? new LocalInstanceHandler());

        created.Handler.InitializeInstance(created);

        foreach (IEngineComponent component in _components)
        {
            component.CreateInstance(created);
        }

        created.Handler.CreateInstance();
        return created;
    }

    private EngineInstance? CreateCompoundInstance(EngineArchetype compound, IInstanceHandler? handler)
    {
        SortedDictionary<uint, EngineInstance> partInstances = [];
        IInstanceHandler? partHandler = handler;

        foreach (ArchetypePart part in compound.Parts)
        {
            if (CreateInstance(part.Archetype, partHandler) is not EngineInstance instance)
            {
                continue;
            }

            instance.RootArchetype = compound;
            instance.Part = part;

            partInstances[part.Crc] = instance;

            compound.AddReference();

            partHandler = null;
        }

        if (partInstances.Count == 0)
        {
            return null;
        }

        EngineInstance? parentInstance = null;

        foreach (ArchetypeJoint joint in compound.Joints)
        {
            if (!partInstances.TryGetValue(joint.Child.Crc, out EngineInstance? childInstance))
            {
                Log.Warning($"Unable to find child part '{joint.Child.Name}' in archetype '{compound.Name}'");
                continue;
            }

            if (!partInstances.TryGetValue(joint.Parent.Crc, out EngineInstance? parent))
            {
                Log.Warning($"Unable to find parent part '{joint.Parent.Name}' in archetype '{compound.Name}'");
                continue;
            }
            parentInstance = parent;

            if (!parentInstance.AddChild(childInstance, joint.Info))
            {
                Log.Warning("Unable to connect child to parent");
            }
        }

        return parentInstance?.Root ?? partInstances.Values.First();
    }

    internal void Destroy(EngineInstance instance)
    {
        if (!instance.IsDestroyed)
        {
            DestroyInstanceTree(instance);
        }
    }

    private void DestroyInstanceTree(EngineInstance instance)
    {
        while (instance.FirstChild is EngineInstance child)
        {
            DestroyInstanceTree(child);
        }

        instance.Handler.DestroyInstance();

        instance.Parent?.RemoveChild(instance);

        foreach (IEngineComponent component in _components)
        {
            component.DestroyInstance(instance);
        }

        ReleaseArchetype(instance.Archetype);

        if (instance.RootArchetype != null)
        {
            ReleaseArchetype(instance.RootArchetype);
        }

        instance.MarkDestroyed();
    }

    public void UpdateComponents(EngineInstance? instance, float seconds)
    {
        if (instance is { IsDestroyed: false })
        {
            instance.UpdateJointsAbove();
            UpdateComponentsBelow(instance, seconds);
        }
    }

    private void UpdateComponentsBelow(EngineInstance instance, float seconds)
    {
        foreach (IEngineComponent component in _components)
        {
            component.UpdateInstance(instance, seconds);
        }
        for (EngineInstance? child = instance.FirstChild; child != null; child = child.Next)
        {
            child.UpdateJoint();
            UpdateComponentsBelow(child, seconds);
        }
    }
}
