using Liberty.Engine.Components;

namespace Liberty.Engine.Scene;

public readonly record struct PartName(string? Name, uint Crc)
{
    public static PartName FromName(string? name) => new(name, name == null ? 0 : DacomCrc.Compute(name));

    public string SafeName => Name ?? "";
}
