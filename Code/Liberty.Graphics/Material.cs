using System.Numerics;
using System.Runtime.InteropServices;

namespace Liberty.Graphics;

[StructLayout(LayoutKind.Sequential)]
public struct Material
{
    public Vector4 Diffuse;
    public Vector4 Ambient;
    public Vector4 Specular;
    public Vector4 Emissive;
    public float Power;
}
