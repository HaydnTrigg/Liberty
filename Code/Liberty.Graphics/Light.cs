using System.Numerics;
using System.Runtime.InteropServices;
using Liberty.Platform;

namespace Liberty.Graphics;

[StructLayout(LayoutKind.Sequential)]
public struct Light
{
    public LightType Type;
    public Vector4 Diffuse;
    public Vector4 Specular;
    public Vector4 Ambient;
    public Vector3 Position;
    public Vector3 Direction;
    public float Range;
    public float Falloff;
    public float ConstantAttenuation;
    public float LinearAttenuation;
    public float QuadraticAttenuation;
    public float Theta;
    public float Phi;
}
