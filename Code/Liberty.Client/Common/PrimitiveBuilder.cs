namespace Liberty.Client.Common;

public class PrimitiveBuilder<TVertex> where TVertex : unmanaged, IPrimitiveVertex
{
    public uint Type;
    public TVertex[]? VertexBuffer;
    public uint CurrentVertex;
    public global::Liberty.Graphics.VertexFormat FvfVertexFlags;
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
        Type = global::Liberty.Graphics.D3D8Values.PrimitivePointList;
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
                Type = global::Liberty.Graphics.D3D8Values.PrimitivePointList;
                break;
            case PrimitiveMode.Lines:
                Type = global::Liberty.Graphics.D3D8Values.PrimitiveLineList;
                break;
            case PrimitiveMode.LineLoop:
                Type = global::Liberty.Graphics.D3D8Values.PrimitiveLineStrip;
                InsertAtEnd = true;
                break;
            case PrimitiveMode.LineStrip:
                Type = global::Liberty.Graphics.D3D8Values.PrimitiveLineStrip;
                break;
            case PrimitiveMode.Triangles:
                Type = global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList;
                break;
            case PrimitiveMode.TriangleStrip:
                Type = global::Liberty.Graphics.D3D8Values.PrimitiveTriangleStrip;
                break;
            case PrimitiveMode.Polygon:
            case PrimitiveMode.TriangleFan:
                Type = global::Liberty.Graphics.D3D8Values.PrimitiveTriangleFan;
                break;
            case PrimitiveMode.QuadStrip:
            case PrimitiveMode.Quads:
                Type = global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList;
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

    protected ref TVertex NextVertex()
    {
        if (QuadMode)
        {
            if ((QuadVertexCount & 3) == 3)
            {
                CurrentVertex += 2;
                VerifyBuffer();
                VertexBuffer![CurrentVertex - 2] = VertexBuffer[CurrentVertex - 5];
                VertexBuffer[CurrentVertex - 1] = VertexBuffer[CurrentVertex - 3];
            }
            QuadVertexCount++;
        }
        return ref VertexBuffer![CurrentVertex];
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
        IndexBuffer![CurrentIndex++] = (ushort)first;
        IndexBuffer[CurrentIndex++] = (ushort)second;
        IndexBuffer[CurrentIndex++] = (ushort)third;
    }

    public void IndexQuad(uint first, uint second, uint third, uint fourth)
    {
        VerifyIndexBuffer(6);
        IndexBuffer![CurrentIndex++] = (ushort)first;
        IndexBuffer[CurrentIndex++] = (ushort)second;
        IndexBuffer[CurrentIndex++] = (ushort)third;
        IndexBuffer[CurrentIndex++] = (ushort)first;
        IndexBuffer[CurrentIndex++] = (ushort)third;
        IndexBuffer[CurrentIndex++] = (ushort)fourth;
    }

    public void EndIndexed()
    {
        if (RenderPipeline != null)
        {
            RenderPipeline.DrawIndexed<TVertex>(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, FvfVertexFlags, VertexBuffer, CurrentVertex, IndexBuffer, CurrentIndex);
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
            VertexBuffer![CurrentVertex] = VertexBuffer[0];
            CurrentVertex++;
        }

        if (RenderPipeline != null)
        {
            RenderPipeline.Draw<TVertex>(Type, FvfVertexFlags, VertexBuffer, CurrentVertex);
        }
    }
}
