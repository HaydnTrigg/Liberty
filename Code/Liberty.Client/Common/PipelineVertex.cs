using System.Runtime.InteropServices;
using Liberty.Platform;

namespace Liberty.Client.Common;

[StructLayout(LayoutKind.Sequential)]
public struct PipelineVertex : IPrimitiveVertex
{
    public Vector Position;
    public byte B;
    public byte G;
    public byte R;
    public byte A;
    public float U;
    public float V;

    public PipelineVertex(Vector position, uint argb, float u, float v)
    {
        Position = position;
        B = (byte)argb;
        G = (byte)(argb >> 8);
        R = (byte)(argb >> 16);
        A = (byte)(argb >> 24);
        U = u;
        V = v;
    }

    static VertexFormat IPrimitiveVertex.FvfVertexTypeFlags => Format;

    Vector IPrimitiveVertex.Position { get => Position; set => Position = value; }
    byte IPrimitiveVertex.B { get => B; set => B = value; }
    byte IPrimitiveVertex.G { get => G; set => G = value; }
    byte IPrimitiveVertex.R { get => R; set => R = value; }
    byte IPrimitiveVertex.A { get => A; set => A = value; }
    float IPrimitiveVertex.U { get => U; set => U = value; }
    float IPrimitiveVertex.V { get => V; set => V = value; }

    public const VertexFormat Format = VertexFormat.Xyz | VertexFormat.Diffuse | VertexFormat.Texture1;
}
