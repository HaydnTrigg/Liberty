using System;
using System.Collections.Generic;
using Liberty.Files.Utf;

namespace Liberty.Engine.Scene.Animation;

public sealed class ScriptArchetype
{
    public string Name { get; private set; } = "";

    public List<ChannelMapping> Channels { get; } = [];

    internal ChannelArchetype? LongestChannel { get; private set; }

    public bool StartHeightValid { get; private set; }

    public float StartHeight { get; private set; }

    public float Duration => LongestChannel?.Duration ?? -1;

    internal void Load(string name, UtfEntry directory)
    {
        Name = name;

        float longestDuration = -1;
        foreach (UtfEntry entry in directory.Children)
        {
            if (!entry.IsDirectory)
            {
                if (entry.Name == "Root height")
                {
                    byte[] bytes = BitConverter.GetBytes(StartHeight);
                    entry.Read(bytes);
                    StartHeight = BitConverter.ToSingle(bytes);
                    StartHeightValid = true;
                }
            }
            else if (!entry.Name.StartsWith('.') && !entry.Name.StartsWith("Event map", StringComparison.Ordinal))
            {
                ChannelMapping mapping = new();
                Channels.Add(mapping);

                if (entry.Name.StartsWith("Joint map", StringComparison.Ordinal))
                {
                    mapping.ReadJoint(entry);
                }
                else if (entry.Name.StartsWith("Object map", StringComparison.Ordinal))
                {
                    mapping.ReadObject(entry);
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
        }
    }
}
