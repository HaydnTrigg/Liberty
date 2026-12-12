using System.Numerics;
using System.Runtime.InteropServices;

namespace Liberty.Graphics.FixedFunction;

[StructLayout(LayoutKind.Sequential)]
internal struct WorldTransform
{
    public Matrix4x4 WorldView;
    public Matrix4x4 Normal;
}
