namespace Liberty.Rendering.Materials;

public enum MaterialBin : uint
{
    Immediate,

    Sorted,

    None = 0xFFFFFFFF,
}
