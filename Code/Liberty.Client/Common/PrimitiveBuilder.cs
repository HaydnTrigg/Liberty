namespace Liberty.Client.Common;

public class PrimitiveBuilder<TVertex> where TVertex : unmanaged, IPrimitiveVertex
{
    public global::Liberty.Files.PrimitiveType Type;
    public TVertex[]? VertexBuffer;
    public uint CurrentVertex;
    public global::Liberty.Platform.VertexFormat FvfVertexFlags;
    public ushort[]? IndexBuffer;
    public uint CurrentIndex;

    protected global::Liberty.Graphics.RenderPipeline? RenderPipeline;
    protected uint BlockSize;
    protected uint VertexCapacity;
    protected uint IndexCapacity;
    protected bool InsertAtEnd;
    protected bool QuadMode;
    protected uint QuadVertexCount;
    protected byte LastR;
    protected byte LastG;
    protected byte LastB;
    protected byte LastA;
    protected float LastU;
    protected float LastV;

    public PrimitiveBuilder(global::Liberty.Graphics.RenderPipeline? pipeline = null, uint blockSize = 128)
    {
        Type = global::Liberty.Files.PrimitiveType.PointList;
        VertexBuffer = null;
        CurrentVertex = 0;
        FvfVertexFlags = TVertex.FvfVertexTypeFlags;
        IndexBuffer = null;
        CurrentIndex = 0;

        RenderPipeline = pipeline;

        BlockSize = blockSize;
        VertexCapacity = 0;
        IndexCapacity = 0;
        InsertAtEnd = false;
        QuadMode = false;
        QuadVertexCount = 0;
        LastR = LastG = LastB = LastA = 255;
        LastU = LastV = 0.0f;
    }

    protected virtual void Destruct()
    {
        if (RenderPipeline != null)
        {
            RenderPipeline = null;
        }

        VertexBuffer = null;
        IndexBuffer = null;
    }

    public void Delete() => Destruct();

    public void SetPipeline(global::Liberty.Graphics.RenderPipeline? pipeline)
    {
        if (RenderPipeline != null)
        {
            RenderPipeline = null;
        }
        if (pipeline != null)
        {
            RenderPipeline = pipeline;
        }
    }

    public void VerifyBuffer()
    {
        if (CurrentVertex >= VertexCapacity)
        {
            TVertex[] grown = new TVertex[VertexCapacity + BlockSize];
            if (VertexBuffer != null)
            {
                global::System.Array.Copy(VertexBuffer, grown, VertexCapacity);
            }
            VertexBuffer = grown;
            VertexCapacity += BlockSize;
        }
    }

    public void VerifyIndexBuffer(uint count)
    {
        if (CurrentIndex + count > IndexCapacity)
        {
            uint grow = BlockSize * 3;
            ushort[] grown = new ushort[IndexCapacity + grow];
            if (IndexBuffer != null)
            {
                global::System.Array.Copy(IndexBuffer, grown, IndexCapacity);
            }
            IndexBuffer = grown;
            IndexCapacity += grow;
        }
    }

    public void Reset()
    {
        CurrentVertex = 0;
        QuadVertexCount = 0;
        QuadMode = false;
        InsertAtEnd = false;
        CurrentIndex = 0;

        VerifyBuffer();
        VerifyIndexBuffer(1);
    }

    public void Begin(PrimitiveMode mode)
    {
        Reset();
        switch (mode)
        {
            case PrimitiveMode.Points:
                Type = global::Liberty.Files.PrimitiveType.PointList;
                break;
            case PrimitiveMode.Lines:
                Type = global::Liberty.Files.PrimitiveType.LineList;
                break;
            case PrimitiveMode.LineLoop:
                Type = global::Liberty.Files.PrimitiveType.LineStrip;
                InsertAtEnd = true;
                break;
            case PrimitiveMode.LineStrip:
                Type = global::Liberty.Files.PrimitiveType.LineStrip;
                break;
            case PrimitiveMode.Triangles:
                Type = global::Liberty.Files.PrimitiveType.TriangleList;
                break;
            case PrimitiveMode.TriangleStrip:
                Type = global::Liberty.Files.PrimitiveType.TriangleStrip;
                break;
            case PrimitiveMode.Polygon:
            case PrimitiveMode.TriangleFan:
                Type = global::Liberty.Files.PrimitiveType.TriangleFan;
                break;
            case PrimitiveMode.QuadStrip:
            case PrimitiveMode.Quads:
                Type = global::Liberty.Files.PrimitiveType.TriangleList;
                QuadMode = true;
                break;
            default:
                break;
        }
    }

    public void Color4f(float r, float g, float b, float a)
    {
        LastR = (byte)DoubleToInt(r * 255.0);
        LastG = (byte)DoubleToInt(g * 255.0);
        LastB = (byte)DoubleToInt(b * 255.0);
        LastA = (byte)DoubleToInt(a * 255.0);
    }

    public void Color3f(float r, float g, float b)
    {
        LastR = (byte)DoubleToInt(r * 255.0);
        LastG = (byte)DoubleToInt(g * 255.0);
        LastB = (byte)DoubleToInt(b * 255.0);
        LastA = 255;
    }

    public void Color4ub(byte r, byte g, byte b, byte a)
    {
        LastR = r;
        LastG = g;
        LastB = b;
        LastA = a;
    }

    public void TexCoord2f(float u, float v)
    {
        LastU = u;
        LastV = v;
    }

    private TVertex[] RequiredVertexBuffer => VertexBuffer ?? throw new System.InvalidOperationException("The builder has no vertex buffer.");

    private ushort[] RequiredIndexBuffer => IndexBuffer ?? throw new System.InvalidOperationException("The builder has no index buffer.");

    protected ref TVertex NextVertex()
    {
        if (QuadMode)
        {
            if ((QuadVertexCount & 3) == 3)
            {
                CurrentVertex += 2;
                VerifyBuffer();
                RequiredVertexBuffer[CurrentVertex - 2] = RequiredVertexBuffer[CurrentVertex - 5];
                RequiredVertexBuffer[CurrentVertex - 1] = RequiredVertexBuffer[CurrentVertex - 3];
            }
            QuadVertexCount++;
        }
        return ref RequiredVertexBuffer[CurrentVertex];
    }

    public ushort Vertex3f(float x, float y, float z)
    {
        ref TVertex vertex = ref NextVertex();
        vertex.R = LastR;
        vertex.G = LastG;
        vertex.B = LastB;
        vertex.A = LastA;
        vertex.U = LastU;
        vertex.V = LastV;
        vertex.Position = new Vector(x, y, z);
        CurrentVertex++;
        VerifyBuffer();
        return (ushort)(CurrentVertex - 1);
    }

    public void Vertex2f(float x, float y)
    {
        Vertex3f(x, y, 0.0f);
    }

    public void IndexTriangle(uint first, uint second, uint third)
    {
        VerifyIndexBuffer(3);
        RequiredIndexBuffer[CurrentIndex++] = (ushort)first;
        RequiredIndexBuffer[CurrentIndex++] = (ushort)second;
        RequiredIndexBuffer[CurrentIndex++] = (ushort)third;
    }

    public void IndexQuad(uint first, uint second, uint third, uint fourth)
    {
        VerifyIndexBuffer(6);
        RequiredIndexBuffer[CurrentIndex++] = (ushort)first;
        RequiredIndexBuffer[CurrentIndex++] = (ushort)second;
        RequiredIndexBuffer[CurrentIndex++] = (ushort)third;
        RequiredIndexBuffer[CurrentIndex++] = (ushort)first;
        RequiredIndexBuffer[CurrentIndex++] = (ushort)third;
        RequiredIndexBuffer[CurrentIndex++] = (ushort)fourth;
    }

    public void EndIndexed()
    {
        if (RenderPipeline != null)
        {
            RenderPipeline.DrawIndexed<TVertex>(global::Liberty.Files.PrimitiveType.TriangleList, FvfVertexFlags, VertexBuffer, CurrentVertex, IndexBuffer, CurrentIndex);
        }
    }

    public void End()
    {
        if (CurrentVertex == 0)
        {
            return;
        }

        if (InsertAtEnd)
        {
            RequiredVertexBuffer[CurrentVertex] = RequiredVertexBuffer[0];
            CurrentVertex++;
        }

        if (RenderPipeline != null)
        {
            RenderPipeline.Draw<TVertex>(Type, FvfVertexFlags, VertexBuffer, CurrentVertex);
        }
    }
}
