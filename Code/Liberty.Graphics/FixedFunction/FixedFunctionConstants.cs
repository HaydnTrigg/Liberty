using System.Numerics;

namespace Liberty.Graphics.FixedFunction;

internal static class FixedFunctionConstants
{
    public const int Lights = 8;

    public const int Stages = 8;

    public const int TransformSlot = 0;

    public const int LightingSlot = 1;

    public const int PixelSlot = 2;

    public const int DrawSlot = 3;

    public static readonly Vector4 NoTexture = new(1, 1, 1, 1);
}
