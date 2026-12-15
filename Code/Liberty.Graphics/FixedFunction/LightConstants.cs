using System.Numerics;
using System.Runtime.InteropServices;
using Liberty.Platform;

namespace Liberty.Graphics.FixedFunction;

[StructLayout(LayoutKind.Sequential)]
internal struct LightConstants
{
    public Vector4 Position;
    public Vector4 Direction;
    public Vector4 Diffuse;
    public Vector4 Specular;
    public Vector4 Ambient;
    public Vector4 Attenuation;
    public Vector4 Spot;
}
