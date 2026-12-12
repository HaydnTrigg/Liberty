using System.Numerics;
using System.Runtime.InteropServices;

namespace Liberty.Graphics.FixedFunction;

[StructLayout(LayoutKind.Sequential)]
internal struct TransformConstants
{
    public Matrix4x4 Projection;
    public WorldTransform World;
}
