using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Materials;

public sealed class UVBone
{
    public float PlaneDistance;

    public float XToUScale;

    public float YToVScale;

    public float MinimumUOffset;

    public float MaximumUOffset;

    public float MinimumVOffset;

    public float MaximumVOffset;

    public bool GetUVOffset(in Vector look, out float uOffset, out float vOffset)
    {
        float u = XToUScale * look.X * PlaneDistance;
        float v = look.Y * YToVScale * PlaneDistance;
        uOffset = 0;
        vOffset = 0;
        bool result = Math.Abs(u) > 1e-4 || Math.Abs(v) > 1e-4;
        if (result)
        {
            if (u < MinimumUOffset)
            {
                u = MinimumUOffset;
            }
            else if (u > MaximumUOffset)
            {
                u = MaximumUOffset;
            }
            if (v < MinimumVOffset)
            {
                v = MinimumVOffset;
            }
            else if (v > MaximumVOffset)
            {
                v = MaximumVOffset;
            }
            uOffset = u;
            vOffset = v;
        }
        return result;
    }
}
