namespace Liberty.Files.FileSystems;

public readonly struct FindData(uint attributes, string name)
{
    public uint Attributes { get; } = attributes;

    public string Name { get; } = name;
}
