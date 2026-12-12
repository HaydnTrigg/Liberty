using System;
using Liberty.Files.FileSystems;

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
        return (name, PartName.FromName(name).Crc);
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
