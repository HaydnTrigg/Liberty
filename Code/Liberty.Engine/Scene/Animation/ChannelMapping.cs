using System;
using Liberty.Files.Utf;

namespace Liberty.Engine.Scene.Animation;

public sealed class ChannelMapping
{
    public ChannelArchetype? Archetype { get; private set; }

    public uint Parent { get; private set; }

    public uint Child { get; private set; }

    public string ParentName { get; private set; } = "";

    public string ChildName { get; private set; } = "";

    internal void ReadJoint(UtfEntry map)
    {
        (ParentName, Parent) = ReadName(map, "Parent name", ParentName);
        (ChildName, Child) = ReadName(map, "Child name", ChildName);
        ReadChannel(map);
    }

    internal void ReadObject(UtfEntry map)
    {
        (ParentName, Parent) = ReadName(map, "Parent name", ParentName);
        ReadChannel(map);
    }

    private static (string Name, uint Crc) ReadName(UtfEntry map, string fileName, string name)
    {
        if (map.File(fileName) is not UtfEntry file)
        {
            return (name, 0);
        }

        byte[] text = new byte[file.Size + 1];
        file.Read(text.AsSpan(0, (int)file.Size));

        name = UtfEntry.CString(text);
        return (name, PartName.FromName(name).Crc);
    }

    private void ReadChannel(UtfEntry map)
    {
        if (map.Directory("Channel") is UtfEntry channel)
        {
            Archetype = new ChannelArchetype();
            Archetype.Load(channel);
        }
    }
}
