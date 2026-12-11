using System;
using System.Runtime.InteropServices;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Interop;

namespace Liberty.Rendering.Alchemy;

[StructLayout(LayoutKind.Sequential)]
internal struct FxVertex
{
    public float X, Y, Z;

    public uint Color;

    public float U, V;
}

internal sealed class FxDrawBatch(AlchemyRenderer renderer)
{
    private FxVertex[] vertices = [];
    private ushort[] indices = [];
    private uint primitiveType;
    private ushort vertexCount;
    private ushort indexCount;
    private bool locked;
    private int vertexLimit;
    private int indexLimit;
    private uint vertexBase;
    private uint indexBase;
    private uint vertexBuffer;
    private Memory<byte> vertexMemory;
    private Memory<ushort> indexMemory;

    public bool Begin(uint type, int maxVertices, int maxIndices)
    {
        vertexLimit = maxVertices;
        indexLimit = maxIndices;
        if (renderer.MaxVertices < maxVertices)
        {
            Log.Error($"Max Vertices exceeded\n  ({maxVertices}) vertices requested from DynamicVB of size {renderer.MaxVertices}\n");
            return false;
        }
        if (renderer.MaxIndices < maxIndices)
        {
            Log.Error($"Max Indices exceeded\n  ({maxIndices}) vertices requested from DynamicVB of size {renderer.MaxIndices}\n");
            return false;
        }

        locked = true;
        vertexBuffer = renderer.VertexBuffer;
        primitiveType = type;
        indexCount = 0;
        vertexCount = 0;
        vertexBase = 0;
        indexBase = 0;
        if (vertices.Length < maxVertices)
        {
            vertices = new FxVertex[maxVertices];
        }
        if (indices.Length < maxIndices)
        {
            indices = new ushort[maxIndices];
        }
        GraphicsResult vertexResult = renderer.Pipeline.LockVertexBuffer(vertexBuffer, ref vertexBase, (uint)maxVertices, out vertexMemory);
        GraphicsResult indexResult = renderer.Pipeline.LockIndexBuffer(RenderPipeline.SpecialId, ref indexBase, (uint)maxIndices, out indexMemory);
        return vertexResult >= 0 && indexResult >= 0;
    }

    public ushort AddVertex(float x, float y, float z, uint color, float u, float v)
    {
        if (vertexCount < vertexLimit)
        {
            vertices[vertexCount] = new FxVertex { X = x, Y = y, Z = z, Color = color, U = u, V = v };
            return vertexCount++;
        }
        vertexCount = (ushort)(vertexLimit + 1);
        return (ushort)vertexLimit;
    }

    public void AddTriangle(ushort a, ushort b, ushort c)
    {
        if (indexCount + 3 <= indexLimit)
        {
            indices[indexCount] = a;
            indices[indexCount + 1] = b;
            indices[indexCount + 2] = c;
            indexCount += 3;
        }
    }

    public void AddQuad(ushort a, ushort b, ushort c, ushort d)
    {
        if (indexCount + 6 <= indexLimit)
        {
            indices[indexCount] = a;
            indices[indexCount + 1] = b;
            indices[indexCount + 2] = c;
            indices[indexCount + 3] = c;
            indices[indexCount + 4] = b;
            indices[indexCount + 5] = d;
            indexCount += 6;
        }
    }

    public int End()
    {
        if (!locked)
        {
            Log.Error("End() called before Begin()\n");
            return 0;
        }
        RenderPipeline pipeline = renderer.Pipeline;
        int written = Math.Min(vertexCount, vertexLimit);
        if (!vertexMemory.IsEmpty)
        {
            vertices.AsSpan(0, written).CopyTo(VertexMemory.As<FxVertex>(vertexMemory, written));
        }
        if (!indexMemory.IsEmpty)
        {
            indices.AsSpan(0, indexCount).CopyTo(indexMemory.Span);
        }
        pipeline.UnlockVertexBuffer(vertexBuffer);
        pipeline.UnlockIndexBuffer(RenderPipeline.SpecialId);
        vertexMemory = default;
        indexMemory = default;

        if (vertexLimit < vertexCount)
        {
            Log.Error("MORE vertices submitted to vertex buffer, than requested at lock\n");
            indexCount = 0;
        }
        if (indexLimit < indexCount)
        {
            Log.Error("MORE indices submitted to vertex buffer, than requested at lock\n");
            indexCount = 0;
        }
        locked = false;
        return indexCount;
    }

    public void Draw()
    {
        if (locked)
        {
            Log.Error("ALDrawContext::End() must be called before ALDrawContext::Draw()\n");
            return;
        }
        RenderPipeline pipeline = renderer.Pipeline;
        if (pipeline.SelectVertexBuffer(vertexBuffer) >= 0 && pipeline.SelectIndexBuffer(RenderPipeline.SpecialId, vertexBase) >= 0)
        {
            pipeline.DrawSelected(primitiveType, indexBase, indexCount);
        }
    }
}
