using Liberty.Client.Common;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Client.Flight;

public class VertexBatch
{
    private PipelineVertex[] _vertices = [];

    public void Reset()
    {
        VertexCount = 0;
        Color = 0xFFFFFFFF;
        TextureU = 0.0f;
        TextureV = 0.0f;
    }

    public bool Begin(int vertexCount)
    {
        Reset();
        if (vertexCount == 0)
        {
            return false;
        }
        if (_vertices.Length < vertexCount)
        {
            _vertices = new PipelineVertex[vertexCount];
        }
        return true;
    }

    public void End()
    {
        if (VertexCount != 0)
        {
            Require(Pipeline).Draw<PipelineVertex>(PrimitiveType.TriangleList, PipelineVertex.Format, _vertices, (uint)VertexCount);
        }
    }

    public void SetTextureCoordinates(float textureU, float textureV)
    {
        TextureU = textureU;
        TextureV = textureV;
    }

    public void SetColor(float r, float g, float b, float a) => Color = PackArgb(r, g, b, a);

    public void Vertex(float x, float y, float z) => _vertices[VertexCount++] = new PipelineVertex(new Vector(x, y, z), Color, TextureU, TextureV);

    public RenderPipeline? Pipeline;
    public int VertexCount;
    public float TextureU;
    public float TextureV;
    public uint Color;

    internal static uint PackArgb(float r, float g, float b, float a) =>
        (uint)(((FloatToInt(a * 255.0f) & 0xff) << 24) | ((FloatToInt(r * 255.0f) & 0xff) << 16) | ((FloatToInt(g * 255.0f) & 0xff) << 8) |
            (FloatToInt(b * 255.0f) & 0xff));
}
