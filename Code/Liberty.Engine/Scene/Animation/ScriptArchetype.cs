using System;
using System.Collections.Generic;
using Liberty.Files.FileSystems;

namespace Liberty.Engine.Scene.Animation;

public sealed class ScriptArchetype
{
    public string Name { get; private set; } = "";

    public List<ChannelMapping> Channels { get; } = [];

    internal ChannelArchetype? LongestChannel { get; private set; }

    public bool StartHeightValid { get; private set; }

    public float StartHeight { get; private set; }

    public float Duration => LongestChannel?.Duration ?? -1;

    internal void Load(string name, FileSystem files)
    {
        Name = name;

        nint search = files.FindFirst("*", out FindData found);
        if (search == FileSystem.InvalidHandle)
        {
            return;
        }

        float longestDuration = -1;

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
                        float channelDuration = mapping.Archetype.Duration;
                        if (longestDuration < channelDuration)
                        {
                            LongestChannel = mapping.Archetype;
                            longestDuration = channelDuration;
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
