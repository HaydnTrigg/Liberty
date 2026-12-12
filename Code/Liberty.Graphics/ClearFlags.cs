namespace Liberty.Graphics;

[System.Flags]
public enum ClearFlags : uint
{
    Color = 1,
    Depth = 2,
    Stencil = 4,
}
