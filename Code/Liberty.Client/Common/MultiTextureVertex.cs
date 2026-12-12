namespace Liberty.Client.Common;

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Sequential)]
public struct MultiTextureVertex : IPrimitiveVertex
{
    public Vector Position;
    public byte B;
    public byte G;
    public byte R;
    public byte A;
    public float U;
    public float V;
    public float SecondU;
    public float SecondV;

    static global::Liberty.Graphics.VertexFormat IPrimitiveVertex.FvfVertexTypeFlags => Format;

    Vector IPrimitiveVertex.Position { get => Position; set => Position = value; }
    byte IPrimitiveVertex.B { get => B; set => B = value; }
    byte IPrimitiveVertex.G { get => G; set => G = value; }
    byte IPrimitiveVertex.R { get => R; set => R = value; }
    byte IPrimitiveVertex.A { get => A; set => A = value; }
    float IPrimitiveVertex.U { get => U; set => U = value; }
    float IPrimitiveVertex.V { get => V; set => V = value; }

    public const global::Liberty.Graphics.VertexFormat Format = global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse | global::Liberty.Graphics.VertexFormat.Texture2;
}
