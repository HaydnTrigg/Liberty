using System;
using System.Collections.Generic;
using System.Buffers.Binary;
using Liberty.Engine.Mathematics;
using Liberty.Files.FileSystems;
using Liberty.Platform;

namespace Liberty.Engine.Scene;

[Flags]
public enum EngineFlags : uint
{
    None = 0,

    DontRecurse = 1,

    UpdateComponents = 2,

    UpdateWithoutDerivatives = 4,

    UpdateWithoutAncestors = 8,
}

public enum JointStateType
{
    Basic,

    FirstDerivative,
}

public sealed class SceneEngine : IEngineServices
{
    public const int InvalidIndex = -1;

    private const int PartNameMax = 64;

    private const int FixSize = PartNameMax * 2 + 12 + 36;
    private const int RevSize = PartNameMax * 2 + 12 + 12 + 36 + 12 + 8;
    private const int CylSize = PartNameMax * 2 + 12 + 12 + 36 + 12 + 16;
    private const int SphereSize = PartNameMax * 2 + 12 + 12 + 36 + 24;

    private static int anonymousNameCounter;

    private readonly Dictionary<int, EngineArchetype> archetypes = [];
    private readonly Dictionary<int, EngineInstance> instances = [];
    private readonly Dictionary<uint, EngineArchetype> archetypeNames = [];
    private readonly List<(string Name, ISceneComponent Component)> loadedComponents = [];
    private readonly List<(string Name, IEngineComponent Component)> engineComponents = [];
    private int nextArchetypeId = 1;
    private int nextInstanceId = 1;

    public FileSystem? SearchPath { get; set; }

    public bool AddComponent(string name, ISceneComponent component)
    {
        if (!component.Initialize(this))
        {
            Log.Warning($"ENGINE::load_engine_components: initialization of '{name}' failed, removing from aggregate");
            return false;
        }

        loadedComponents.Add((name, component));
        if (component is IEngineComponent engineComponent)
        {
            engineComponents.Add((name, engineComponent));
        }
        return true;
    }

    public T? GetComponent<T>() where T : class
    {
        foreach ((string _, ISceneComponent component) in loadedComponents)
        {
            if (component is T found)
            {
                return found;
            }
        }
        return null;
    }

    private GenResult CreateFileSystem(string? fileName, out FileSystem? created, FileSystem? factory)
    {
        created = null;
        if (fileName == null)
        {
            return GenResult.InvalidParameters;
        }

        OpenDescription description = SceneFiles.Describe(fileName);

        if (factory == null)
        {
            bool fullPath = (fileName.Length > 1 && fileName[1] == ':') || fileName.StartsWith(@"\\", StringComparison.Ordinal);
            if (!fullPath)
            {
                factory = SearchPath;
            }
        }

        return factory != null ? factory.CreateInstance(description, out created) : FileSystemFactory.Create(description, out created);
    }

    public EngineArchetype? GetArchetype(int archetype) =>
        archetype != InvalidIndex && archetypes.TryGetValue(archetype, out EngineArchetype? found) ? found : null;

    private int GetArchetypeIndex(PartName name)
    {
        if (name.Crc == 0)
        {
            return InvalidIndex;
        }
        return archetypeNames.TryGetValue(name.Crc, out EngineArchetype? found) ? found.Id : InvalidIndex;
    }

    public int AllocateArchetype(PartName name)
    {
        if (name.Crc == 0)
        {
            string anonymous;
            do
            {
                anonymous = $"anonymous-{anonymousNameCounter++}";
            }
            while (GetArchetypeIndex(PartName.Of(anonymous)) != InvalidIndex);

            name = PartName.Of(anonymous);
        }

        EngineArchetype archetype = new(nextArchetypeId++, name);
        archetypes.Add(archetype.Id, archetype);

        archetypeNames.TryAdd(name.Crc, archetype);

        HoldArchetype(archetype.Id);

        return archetype.Id;
    }

    public int CreateArchetype(PartName name, FileSystem? files)
    {
        if (name.Crc == 0)
        {
            return InvalidIndex;
        }

        int archetype = GetArchetypeIndex(name);
        if (archetype != InvalidIndex)
        {
            HoldArchetype(archetype);
            return archetype;
        }

        if (files == null)
        {
            return InvalidIndex;
        }

        archetype = AllocateArchetype(name);
        if (archetype == InvalidIndex)
        {
            return InvalidIndex;
        }

        bool compound = false;
        if (files.CreateInstance(SceneFiles.Describe("Cmpnd"), out FileSystem? compoundDirectory) == GenResult.Ok && compoundDirectory != null)
        {
            compound = CreateCompoundArchetype(archetype, compoundDirectory, files);
        }
        compoundDirectory?.Release();

        if (!compound)
        {
            foreach ((string _, IEngineComponent component) in engineComponents)
            {
                component.CreateArchetype(archetype, files);
            }
        }

        return archetype;
    }

    public void HoldArchetype(int archetype) => GetArchetype(archetype)?.AddReference(this);

    public void ReleaseArchetype(int archetype)
    {
        EngineArchetype? found = GetArchetype(archetype);
        if (found == null || found.ReleaseReference(this) != 0)
        {
            return;
        }

        foreach ((string _, IEngineComponent component) in engineComponents)
        {
            component.DestroyArchetype(archetype);
        }

        if (!archetypeNames.Remove(found.Crc))
        {
            Log.Error($"Failed to find {found.Name} in archetype name map");
        }

        archetypes.Remove(archetype);
    }

    public int GetArchetypeByName(PartName name)
    {
        int archetype = GetArchetypeIndex(name);
        if (archetype != InvalidIndex)
        {
            HoldArchetype(archetype);
        }
        return archetype;
    }

    public object? QueryArchetypeInterface(int archetype, string? interfaceName)
    {
        if (archetype == InvalidIndex || interfaceName == null)
        {
            return null;
        }
        foreach ((string _, IEngineComponent component) in engineComponents)
        {
            if (component.QueryArchetypeInterface(archetype, interfaceName) is object found)
            {
                return found;
            }
        }
        return null;
    }

    public bool IsArchetypeCompound(int archetype) => GetArchetype(archetype) is { Parts.Count: > 0 };

    public bool EnumerateArchetypeParts(int archetype, Func<int, int, bool> callback)
    {
        if (archetype == InvalidIndex || GetArchetype(archetype) is not EngineArchetype found)
        {
            return false;
        }
        foreach (ArchetypePart part in found.Parts)
        {
            if (!callback(archetype, part.Archetype!.Id))
            {
                break;
            }
        }
        return true;
    }

    public string? GetArchetypePartName(int archetype, int partArchetype)
    {
        if (GetArchetype(archetype) is not EngineArchetype found)
        {
            return null;
        }
        foreach (ArchetypePart part in found.Parts)
        {
            if (part.Archetype?.Id == partArchetype)
            {
                return part.Name;
            }
        }
        return null;
    }

    private bool CreateCompoundArchetypePart(string partDirectory, FileSystem compoundDirectory, nint search, FileSystem partFiles,
        ArchetypePart part)
    {
        string? fileName = null;
        bool haveNames = false;

        if (compoundDirectory.CreateInstance(SceneFiles.Describe(partDirectory, search), out FileSystem? names) == GenResult.Ok && names != null)
        {
            string? partName = SceneFiles.ReadString(names, "Object name", PartNameMax);
            fileName = SceneFiles.ReadString(names, "File name", PartNameMax);
            part.Name = partName ?? "";
            haveNames = partName != null && fileName != null;
        }
        names?.Release();

        if (!haveNames)
        {
            return false;
        }

        if (CreateFileSystem(fileName, out FileSystem? partFile, partFiles) != GenResult.Ok)
        {
            partFile?.Release();
            if (CreateFileSystem(fileName, out partFile, null) != GenResult.Ok)
            {
                partFile?.Release();
                return false;
            }
        }

        int partArchetype = CreateArchetype(PartName.Of(fileName), partFile);
        partFile?.Release();
        if (partArchetype == InvalidIndex)
        {
            return false;
        }

        part.Archetype = GetArchetype(partArchetype);
        part.Crc = PartName.Of(part.Name).Crc;
        return true;
    }

    private bool CreateCompoundArchetype(int archetype, FileSystem compoundDirectory, FileSystem partFiles)
    {
        EngineArchetype? compound = GetArchetype(archetype);
        if (compound == null)
        {
            return false;
        }

        ArchetypePart root = new();
        compound.Parts.Add(root);
        if (!CreateCompoundArchetypePart("Root", compoundDirectory, FileSystem.InvalidHandle, partFiles, root))
        {
            Log.Warning("Engine: create_compound_archetype: unable to create part archetype, ignoring...");
            compound.Parts.Remove(root);
        }

        nint search = compoundDirectory.FindFirst("Part*", out FindData found);
        if (search != FileSystem.InvalidHandle)
        {
            do
            {
                ArchetypePart part = new();
                compound.Parts.Add(part);
                if (!CreateCompoundArchetypePart(found.Name, compoundDirectory, search, partFiles, part))
                {
                    compound.Parts.Remove(part);
                    Log.Warning("Engine: create_compound_archetype: unable to create part archetype, ignoring...");
                }
            }
            while (compoundDirectory.FindNext(search, out found));

            compoundDirectory.FindClose(search);
        }

        if (!compoundDirectory.SetCurrentDirectory("Cons"))
        {
            return true;
        }

        search = compoundDirectory.FindFirst("*", out found);
        if (search != FileSystem.InvalidHandle)
        {
            byte[] record = new byte[CylSize];

            do
            {
                if (found.Name.StartsWith('.'))
                {
                    continue;
                }

                nint file = compoundDirectory.OpenChild(SceneFiles.Describe(found.Name, search));
                if (file == FileSystem.InvalidHandle)
                {
                    continue;
                }

                uint fileSize = compoundDirectory.GetSize(file, out _);

                JointType type = JointInfo.GetTypeFromName(found.Name);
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
                    if (!compoundDirectory.Read(file, bytes, out uint read) || read != recordSize)
                    {
                        continue;
                    }

                    string parentName = SceneFiles.CString(record);
                    string childName = SceneFiles.CString(record.AsSpan(PartNameMax));

                    ArchetypePart? parent = compound.GetPart(PartName.Of(parentName));
                    ArchetypePart? child = compound.GetPart(PartName.Of(childName));

                    if (parent == null || child == null)
                    {
                        Log.Warning($"Joint {parentName}<->{childName} not found!");
                        continue;
                    }

                    compound.Joints.Add(new ArchetypeJoint(parent, child, ReadJoint(type, bytes[(PartNameMax * 2)..])));
                }

                compoundDirectory.CloseHandle(file);
            }
            while (compoundDirectory.FindNext(search, out found));

            compoundDirectory.FindClose(search);
        }

        compoundDirectory.SetCurrentDirectory("..");

        return true;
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
        Span<float> floats = stackalloc float[9];
        for (int index = 0; index < 9; index++)
        {
            floats[index] = ReadFloat(bytes, offset + index * 4);
        }
        return Matrix3.From(floats);
    }

    public EngineInstance? GetInstance(int instance) =>
        instance != InvalidIndex && instances.TryGetValue(instance, out EngineInstance? found) ? found : null;

    public int CreateInstance(int archetype, IInstanceHandler? handler)
    {
        EngineArchetype? found = GetArchetype(archetype);
        if (found == null)
        {
            return InvalidIndex;
        }

        int instance;
        if (found.Parts.Count > 0)
        {
            instance = CreateCompoundInstance(archetype, handler);
            if (instance == InvalidIndex)
            {
                return InvalidIndex;
            }

            EngineInstance root = GetInstance(instance)!;
            root.Handler!.CreateInstance(instance);
        }
        else
        {
            HoldArchetype(archetype);

            EngineInstance created = new(nextInstanceId++, found);
            instances.Add(created.Id, created);
            instance = created.Id;

            SetInstanceHandler(instance, handler);

            foreach ((string _, IEngineComponent component) in engineComponents)
            {
                component.CreateInstance(instance, archetype);
            }

            created.Handler!.CreateInstance(instance);
        }
        return instance;
    }

    private int CreateCompoundInstance(int rootArchetype, IInstanceHandler? handler)
    {
        EngineArchetype? compound = GetArchetype(rootArchetype);
        if (compound == null)
        {
            return InvalidIndex;
        }

        SortedDictionary<uint, EngineInstance> partInstances = [];
        IInstanceHandler? partHandler = handler;

        foreach (ArchetypePart part in compound.Parts)
        {
            int partInstance = CreateInstance(part.Archetype!.Id, partHandler);
            if (partInstance == InvalidIndex)
            {
                continue;
            }

            EngineInstance instance = GetInstance(partInstance)!;
            instance.RootArchetype = compound;
            instance.Part = part;

            partInstances[part.Crc] = instance;

            HoldArchetype(rootArchetype);

            partHandler = null;
        }

        if (partInstances.Count == 0)
        {
            return InvalidIndex;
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

            if (!Join(parentInstance, childInstance, joint.Info))
            {
                Log.Warning("Unable to connect child to parent");
            }
        }

        if (parentInstance != null)
        {
            while (parentInstance.Parent != null)
            {
                parentInstance = parentInstance.Parent;
            }
        }
        else
        {
            foreach (EngineInstance first in partInstances.Values)
            {
                parentInstance = first;
                break;
            }
        }

        return parentInstance!.Id;
    }

    public void DestroyInstance(int instance)
    {
        if (GetInstance(instance) is EngineInstance found)
        {
            DestroyInstanceTree(found);
        }
    }

    private void DestroyInstanceTree(EngineInstance instance)
    {
        while (instance.FirstChild is EngineInstance child)
        {
            DestroyInstanceTree(child);
        }

        instance.Handler!.DestroyInstance(instance.Id);

        if (instance.Parent != null)
        {
            Unjoin(instance);
        }

        foreach ((string _, IEngineComponent component) in engineComponents)
        {
            component.DestroyInstance(instance.Id);
        }

        instance.Handler = null;

        ReleaseArchetype(instance.Archetype.Id);

        if (instance.RootArchetype != null)
        {
            ReleaseArchetype(instance.RootArchetype.Id);
        }

        instances.Remove(instance.Id);
    }

    public int GetInstanceArchetype(int instance)
    {
        if (GetInstance(instance) is not EngineInstance found)
        {
            return InvalidIndex;
        }
        HoldArchetype(found.Archetype.Id);
        return found.Archetype.Id;
    }

    public void SetInstanceHandler(int instance, IInstanceHandler? handler)
    {
        if (GetInstance(instance) is not EngineInstance found)
        {
            return;
        }

        IInstanceHandler? oldHandler = found.Handler;

        IInstanceHandler newHandler;
        if (handler == null)
        {
            found.HasLocalHandler = true;
            newHandler = new LocalInstanceHandler();
        }
        else
        {
            found.HasLocalHandler = false;
            newHandler = handler;
        }

        if (newHandler == oldHandler)
        {
            return;
        }

        newHandler.InitializeInstance(instance);

        if (oldHandler != null)
        {
            newHandler.SetTransform(instance, oldHandler.GetTransform(instance));
            oldHandler.GetCenteredRadius(instance, out float radius, out Vector center);
            newHandler.SetCenteredRadius(instance, radius, center);
            newHandler.SetInstanceFlags(instance, oldHandler.GetInstanceFlags(instance));

            oldHandler.DestroyInstance(instance);
        }

        found.Handler = newHandler;
    }

    public object? QueryInstanceInterface(int instance, string? interfaceName)
    {
        if (instance == InvalidIndex || interfaceName == null)
        {
            return null;
        }
        foreach ((string _, IEngineComponent component) in engineComponents)
        {
            if (component.QueryInstanceInterface(instance, interfaceName) is object found)
            {
                return found;
            }
        }
        return null;
    }

    public void SetUserData(int instance, nint data)
    {
        if (GetInstance(instance) is EngineInstance found)
        {
            found.UserData = data;
        }
    }

    public uint GetInstanceFlags(int instance) => GetInstance(instance)?.Handler!.GetInstanceFlags(instance) ?? 0;

    public nint GetUserData(int instance) => GetInstance(instance)?.UserData ?? 0;

    public void SetUserObject(int instance, object? value)
    {
        if (GetInstance(instance) is EngineInstance found)
        {
            found.UserObject = value;
        }
    }

    public object? GetUserObject(int instance) => GetInstance(instance)?.UserObject;

    public void SetInstanceBoundingSphere(int instance, EngineFlags flags, float radius, in Vector center) =>
        GetInstance(instance)?.SetBoundingSphere(radius, center, (flags & EngineFlags.DontRecurse) != 0);

    public void GetInstanceBoundingSphere(int instance, EngineFlags flags, out float radius, out Vector center)
    {
        if (GetInstance(instance) is not EngineInstance found)
        {
            radius = -1.0f;
            center = default;
            return;
        }
        found.GetBoundingSphere((flags & EngineFlags.DontRecurse) == 0, out radius, out center);
    }

    public void SetPosition(int instance, in Vector position) => GetInstance(instance)?.Handler!.SetPosition(instance, position);

    public Vector GetPosition(int instance) => GetInstance(instance)?.Handler!.GetPosition(instance) ?? default;

    public void SetOrientation(int instance, in Matrix3 orientation) => GetInstance(instance)?.Handler!.SetOrientation(instance, orientation);

    public Matrix3 GetOrientation(int instance) => GetInstance(instance)?.Handler!.GetOrientation(instance) ?? Matrix3.Identity;

    public void SetTransform(int instance, in Transform transform) => GetInstance(instance)?.Handler!.SetTransform(instance, transform);

    public Transform GetTransform(int instance) => GetInstance(instance)?.Handler!.GetTransform(instance) ?? Transform.Identity;

    public void UpdateInstance(int instance, EngineFlags flags, float dt)
    {
        if (GetInstance(instance) is not EngineInstance found)
        {
            return;
        }

        if ((flags & EngineFlags.UpdateWithoutAncestors) == 0)
        {
            UpdateJointsAbove(found);
        }

        UpdateInstance(found, flags, dt);
    }

    private void UpdateInstance(EngineInstance instance, EngineFlags flags, float dt)
    {
        if ((flags & EngineFlags.UpdateComponents) != 0)
        {
            foreach ((string _, IEngineComponent component) in engineComponents)
            {
                component.UpdateInstance(instance.Id, dt);
            }
        }

        if ((flags & EngineFlags.DontRecurse) == 0)
        {
            for (EngineInstance? child = instance.FirstChild; child != null; child = child.Next)
            {
                child.UpdateJoint();

                UpdateInstance(child, flags, dt);
            }
        }
    }

    private static void UpdateJointsAbove(EngineInstance? instance)
    {
        if (instance?.Parent != null)
        {
            UpdateJointsAbove(instance.Parent);

            instance.UpdateJoint();
        }
    }

    public bool CreateJoint(int parent, int child, in JointInfo info)
    {
        if (GetInstance(parent) is not EngineInstance parentInstance)
        {
            return false;
        }

        if (GetInstance(child) is not EngineInstance childInstance)
        {
            Log.Warning($"Engine: create_joint: Failing to connect {parent} <- {child}, invalid instances.");
            return false;
        }

        if (childInstance.Parent != null)
        {
            Log.Warning($"Engine: create_joint: Failing to connect {parent} <- {child}, child already has a parent.");
            return false;
        }

        Join(parentInstance, childInstance, info);

        UpdateInstance(child, EngineFlags.None, 0.0f);

        return true;
    }

    public bool DestroyJoint(int parent, int child)
    {
        if (GetInstance(child) is not EngineInstance childInstance)
        {
            Log.Warning($"Engine: destroy_joint: Failing to disconnect {parent} <- {child}, child not found.");
            return false;
        }

        EngineInstance? parentInstance = childInstance.Parent;
        if (parentInstance == null)
        {
            Log.Warning($"Engine: destroy_joint: Failing to disconnect {parent} <- {child}, not connected.");
            return false;
        }

        Unjoin(childInstance);

        return true;
    }

    private static bool Join(EngineInstance parent, EngineInstance child, in JointInfo info) => parent.AddChild(child, info);

    private static void Unjoin(EngineInstance child) => child.Parent!.RemoveChild(child);

    public int GetInstanceRoot(int instance)
    {
        EngineInstance? found = GetInstance(instance);
        if (found == null)
        {
            return InvalidIndex;
        }
        while (found.Parent != null)
        {
            found = found.Parent;
        }
        return found.Id;
    }

    public int GetInstanceParent(int instance) => GetInstance(instance)?.Parent?.Id ?? InvalidIndex;

    public int GetInstanceChildNext(int parent, EngineFlags flags, int previous)
    {
        EngineInstance? parentInstance = GetInstance(parent);
        EngineInstance? child = GetInstance(previous);

        if (parentInstance == null)
        {
            return InvalidIndex;
        }

        if (child == null)
        {
            return parentInstance.FirstChild?.Id ?? InvalidIndex;
        }

        if ((flags & EngineFlags.DontRecurse) != 0)
        {
            return child.Next?.Id ?? InvalidIndex;
        }

        if (child.FirstChild != null)
        {
            return child.FirstChild.Id;
        }

        do
        {
            if (child.Next != null)
            {
                return child.Next.Id;
            }
            child = child.Parent;
        }
        while (child != null && child != parentInstance);

        return InvalidIndex;
    }

    public PartName GetInstancePartName(int instance)
    {
        EngineInstance? found = GetInstance(instance);
        if (found?.RootArchetype == null || found.Part == null)
        {
            return new PartName(null, 0);
        }
        return new PartName(found.Part.Name, found.Part.Crc);
    }

    public JointInfo? GetJointInfo(int child)
    {
        EngineInstance? found = GetInstance(child);
        if (found?.Parent == null)
        {
            return null;
        }
        return found.Joint.Info;
    }

    public bool GetJointState(int child, JointStateType type, Span<float> state)
    {
        EngineInstance? found = GetInstance(child);
        if (found?.Parent == null)
        {
            return false;
        }
        if (type == JointStateType.Basic)
        {
            found.Joint.GetStateVector(state);
        }
        return true;
    }

    public bool SetJointState(int child, JointStateType type, ReadOnlySpan<float> state)
    {
        EngineInstance? found = GetInstance(child);
        if (found?.Parent == null)
        {
            return false;
        }
        if (type == JointStateType.Basic)
        {
            found.Joint.SetStateVector(state);
        }
        return true;
    }

    public static int IdOf(nint value) => value >= int.MinValue && value <= int.MaxValue ? (int)value : InvalidIndex;

    Transform IEngineServices.GetTransform(nint instance) => GetTransform(IdOf(instance));

    void IEngineServices.GetBoundingSphere(nint instance, EngineFlags flags, out float radius, out Vector center) =>
        GetInstanceBoundingSphere(IdOf(instance), flags, out radius, out center);

    void IEngineServices.SetBoundingSphere(nint instance, EngineFlags flags, float radius, Vector center) =>
        SetInstanceBoundingSphere(IdOf(instance), flags, radius, center);

    nint IEngineServices.GetArchetype(nint instance) => GetInstance(IdOf(instance))?.Archetype.Id ?? InvalidIndex;

    nint IEngineServices.GetRoot(nint instance) => GetInstanceRoot(IdOf(instance));

    nint IEngineServices.GetParent(nint instance) => GetInstanceParent(IdOf(instance));

    nint IEngineServices.GetChildNext(nint parent, EngineFlags flags, nint previous) => GetInstanceChildNext(IdOf(parent), flags, IdOf(previous));

    uint IEngineServices.GetFlags(nint instance) => GetInstanceFlags(IdOf(instance));

    object? IEngineServices.GetUserObject(nint instance) => GetUserObject(IdOf(instance));
}
