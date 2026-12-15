using System;

namespace Liberty.Client.Flight;

public class VertexBatch
{
    public VertexBatch(global::Liberty.Platform.VertexFormat format)
    {
        this.Format = format;
        Pipeline = null;
        VertexBufferManager = null;
        Reset();
    }

    public void Reset()
    {
        VertexCount = 0;
        Color = 0xFFFFFFFF;
        TextureU = 0.0f;
        TextureV = 0.0f;
    }

    public void SetBuffers(global::Liberty.Graphics.RenderPipeline? pipeline, global::Liberty.Graphics.RenderPipeline? vertexBufferManager)
    {
        if (Pipeline != null)
        {
            Pipeline = null;
        }
        if (VertexBufferManager != null)
        {
            VertexBufferManager = null;
        }
        if (pipeline != null)
        {
            Pipeline = pipeline;
        }
        if (vertexBufferManager != null)
        {
            VertexBufferManager = vertexBufferManager;
        }
    }

    public bool Begin(int vertexCount)
    {
        Reset();
        if (vertexCount == 0)
        {
            return false;
        }
        if (Require(VertexBufferManager).AcquireVertexBuffer(Format, (uint)vertexCount, out Acquired) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return false;
        }
        VertexStream.SetStreams(Positions, Colors, TextureCoordinates, Acquired, Acquired.VertexFormat);
        return true;
    }

    public void End()
    {
        Require(VertexBufferManager).ReleaseVertexBuffer(Acquired.VertexBuffer);
        if (VertexCount != 0)
        {
            Require(Pipeline).DrawVertexBuffer(global::Liberty.Files.PrimitiveType.TriangleList, Acquired.VertexBuffer, Acquired.Offset, (uint)VertexCount);
        }
    }

    public void SetTextureCoordinates(float textureU, float textureV)
    {
        TextureU = textureU;
        TextureV = textureV;
    }

    public void SetColor(float r, float g, float b, float a)
    {
        Color = PackArgb(r, g, b, a);
    }

    public void Vertex(float x, float y, float z)
    {
        VertexCount++;
        Positions.AsVector() = new Vector(x, y, z);
        Positions.Next();
        Colors.AsColor() = Color;
        Colors.Next();
        TextureCoordinates.AsFloats()[0] = TextureU;
        TextureCoordinates.AsFloats()[1] = TextureV;
        TextureCoordinates.Next();
    }

    public global::Liberty.Platform.VertexFormat Format;
    public global::Liberty.Graphics.RenderPipeline? Pipeline;
    public global::Liberty.Graphics.RenderPipeline? VertexBufferManager;
    public global::Liberty.Graphics.VertexAcquire Acquired;
    public int VertexCount;
    public float TextureU;
    public float TextureV;
    public uint Color;
    public VertexStream Positions = new();
    public VertexStream Colors = new();
    public VertexStream TextureCoordinates = new();

    internal static uint PackArgb(float r, float g, float b, float a)
    {
        return (uint)(((FloatToInt(a * 255.0f) & 0xff) << 24) | ((FloatToInt(r * 255.0f) & 0xff) << 16) | ((FloatToInt(g * 255.0f) & 0xff) << 8) |
            (FloatToInt(b * 255.0f) & 0xff));
    }
}
