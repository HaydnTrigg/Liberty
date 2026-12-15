using System.Numerics;
using System.Runtime.InteropServices;

namespace Liberty.Graphics.FixedFunction;

[StructLayout(LayoutKind.Sequential)]
internal struct StageConstants
{
    public const uint Texture2D = 1;

    public const uint TextureCube = 2;

    public uint ColorOperation;
    public uint ColorArgument1;
    public uint ColorArgument2;
    public uint ColorArgument0;
    public uint AlphaOperation;
    public uint AlphaArgument1;
    public uint AlphaArgument2;
    public uint AlphaArgument0;
    public uint ResultArgument;
    public uint CoordinateIndex;
    public uint TransformFlags;
    public uint TextureKind;
    public Matrix4x4 Transform;
}
