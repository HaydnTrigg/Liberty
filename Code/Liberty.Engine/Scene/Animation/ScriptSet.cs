using System;
using System.Collections.Generic;
using Liberty.Files.FileSystems;
using Liberty.Platform;

namespace Liberty.Engine.Scene.Animation;

public sealed class ChannelMapping
{
    public ChannelArchetype? Archetype { get; private set; }

    public uint Parent { get; private set; }

    public uint Child { get; private set; }

    public string ParentName { get; private set; } = "";

    public string ChildName { get; private set; } = "";

    internal void ReadJoint(FileSystem files)
    {
        (ParentName, Parent) = ReadName(files, "Parent name", ParentName);
        (ChildName, Child) = ReadName(files, "Child name", ChildName);
        ReadChannel(files);
    }

    internal void ReadObject(FileSystem files)
    {
        (ParentName, Parent) = ReadName(files, "Parent name", ParentName);
        ReadChannel(files);
    }

    private static (string Name, uint Crc) ReadName(FileSystem files, string fileName, string name)
    {
        nint handle = files.OpenChild(SceneFiles.Describe(fileName));
        if (handle == FileSystem.InvalidHandle)
        {
            return (name, 0);
        }

        uint size = files.GetSize(handle, out _);

        byte[] text = new byte[size + 1];
        files.Read(handle, text.AsSpan(0, (int)size), out _);

        files.CloseHandle(handle);

        name = SceneFiles.CString(text);
        return (name, PartName.Of(name).Crc);
    }

    private void ReadChannel(FileSystem files)
    {
        if (files.SetCurrentDirectory("Channel"))
        {
            Archetype = new ChannelArchetype();
            Archetype.Load(files);

            files.SetCurrentDirectory("..");
        }
    }
}

public sealed class ScriptArchetype
{
    public string Name { get; private set; } = "";

    public List<ChannelMapping> Channels { get; } = [];

    internal ChannelArchetype? LongestChannel { get; private set; }

    public bool StartHeightValid { get; private set; }

    public float StartHeight { get; private set; }

    public float Duration => LongestChannel?.Duration ?? -1;

    internal void Init(string name, FileSystem files)
    {
        Name = name;

        nint search = files.FindFirst("*", out FindData found);
        if (search == FileSystem.InvalidHandle)
        {
            return;
        }

        float duration = -1;

        do
        {
            if ((found.Attributes & FileAttribute.Directory) == 0)
            {
                if (found.Name == "Root height")
                {
                    nint handle = files.OpenChild(SceneFiles.Describe(found.Name, search));
                    if (handle != FileSystem.InvalidHandle)
                    {
                        byte[] bytes = new byte[4];
                        BitConverter.TryWriteBytes(bytes, StartHeight);
                        files.Read(handle, bytes, out _);
                        StartHeight = BitConverter.ToSingle(bytes);
                        files.CloseHandle(handle);

                        StartHeightValid = true;
                    }
                }
            }
            else if (!found.Name.StartsWith('.'))
            {
                files.CreateInstance(SceneFiles.Describe(found.Name, search), out FileSystem? map);

                if (map != null && !found.Name.StartsWith("Event map", StringComparison.Ordinal))
                {
                    ChannelMapping mapping = new();
                    Channels.Add(mapping);

                    if (found.Name.StartsWith("Joint map", StringComparison.Ordinal))
                    {
                        mapping.ReadJoint(map);
                    }
                    else if (found.Name.StartsWith("Object map", StringComparison.Ordinal))
                    {
                        mapping.ReadObject(map);
                    }

                    if (mapping.Archetype != null)
                    {
                        float d = mapping.Archetype.Duration;
                        if (duration < d)
                        {
                            LongestChannel = mapping.Archetype;
                            duration = d;
                        }
                    }
                }
                map?.Release();
            }
        }
        while (files.FindNext(search, out found));

        files.FindClose(search);
    }
}

public sealed class ScriptSet
{
    public SortedDictionary<uint, ScriptArchetype> Scripts { get; } = [];

    internal GenResult Load(FileSystem files)
    {
        if (!files.SetCurrentDirectory("Animation"))
        {
            return GenResult.Generic;
        }

        if (files.SetCurrentDirectory("Script"))
        {
            nint search = files.FindFirst("*", out FindData found);
            if (search != FileSystem.InvalidHandle)
            {
                do
                {
                    if (!found.Name.StartsWith('.'))
                    {
                        files.CreateInstance(SceneFiles.Describe(found.Name, search), out FileSystem? script);

                        if ((found.Attributes & FileAttribute.Directory) != 0 && script != null)
                        {
                            GetOrAdd(PartName.Of(found.Name).Crc).Init(found.Name, script);
                        }
                        script?.Release();
                    }
                }
                while (files.FindNext(search, out found));

                files.FindClose(search);
            }

            files.SetCurrentDirectory("..");
        }

        files.SetCurrentDirectory("..");
        return GenResult.Ok;
    }

    internal GenResult LoadSubset(FileSystem files, IReadOnlyList<string?> names)
    {
        if (!files.SetCurrentDirectory("Animation"))
        {
            return GenResult.Generic;
        }

        if (files.SetCurrentDirectory("Script"))
        {
            foreach (string? name in names)
            {
                if (name == null)
                {
                    Log.Warning("Null name in animation sub set. Aborting subset load.\n");
                    break;
                }

                if ((files.GetAttributes(name) & FileAttribute.Directory) != 0)
                {
                    if (!Scripts.ContainsKey(PartName.Of(name).Crc))
                    {
                        if (files.CreateInstance(SceneFiles.Describe(name), out FileSystem? script) == GenResult.Ok && script != null)
                        {
                            GetOrAdd(PartName.Of(name).Crc).Init(name, script);
                        }
                        else
                        {
                            Log.Warning($"Failed to open animation \"{name}\". Skipping.\n");
                        }
                        script?.Release();
                    }
                }
                else
                {
                    Log.Warning($"Unknown or old style animation \"{name}\". Skipping.\n");
                }
            }

            files.SetCurrentDirectory("..");
        }

        files.SetCurrentDirectory("..");
        return GenResult.Ok;
    }

    internal GenResult UnloadSubset(IReadOnlyList<string?> names)
    {
        foreach (string? name in names)
        {
            if (name != null && !Scripts.Remove(PartName.Of(name).Crc))
            {
                Log.Warning($"Failed to remove animation \"{name}\".\n");
            }
        }
        return GenResult.Ok;
    }

    internal static GenResult EnumerateScripts(Action<string> callback, FileSystem files)
    {
        GenResult result = GenResult.Generic;

        if (files.SetCurrentDirectory("Animation"))
        {
            if (files.SetCurrentDirectory("Script"))
            {
                result = GenResult.Ok;

                nint search = files.FindFirst("*", out FindData found);
                if (search != FileSystem.InvalidHandle)
                {
                    do
                    {
                        if (!found.Name.StartsWith('.') && (found.Attributes & FileAttribute.Directory) != 0)
                        {
                            callback(found.Name);
                        }
                    }
                    while (files.FindNext(search, out found));

                    files.FindClose(search);
                }

                files.SetCurrentDirectory("..");
            }

            files.SetCurrentDirectory("..");
        }
        return result;
    }

    private ScriptArchetype GetOrAdd(uint crc)
    {
        if (!Scripts.TryGetValue(crc, out ScriptArchetype? script))
        {
            script = new ScriptArchetype();
            Scripts.Add(crc, script);
        }
        return script;
    }
}
