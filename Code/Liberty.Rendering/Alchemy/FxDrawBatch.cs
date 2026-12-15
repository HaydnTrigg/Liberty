using System;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxDrawBatch(AlchemyRenderer renderer)
{
    private FxVertex[] _vertices = [];
    private ushort[] _indices = [];
    private PrimitiveType _primitiveType;
    private ushort _vertexCount;
    private ushort _indexCount;
    private bool _locked;
    private int _vertexLimit;
    private int _indexLimit;
    private uint _vertexBase;
    private uint _indexBase;
    private uint _vertexBuffer;
    private Memory<byte> _vertexMemory;
    private Memory<ushort> _indexMemory;

    public bool Begin(PrimitiveType type, int maxVertices, int maxIndices)
    {
        _vertexLimit = maxVertices;
        _indexLimit = maxIndices;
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

        _locked = true;
        _vertexBuffer = renderer.VertexBuffer;
        _primitiveType = type;
        _indexCount = 0;
        _vertexCount = 0;
        _vertexBase = 0;
        _indexBase = 0;
        if (_vertices.Length < maxVertices)
        {
            _vertices = new FxVertex[maxVertices];
        }
        if (_indices.Length < maxIndices)
        {
            _indices = new ushort[maxIndices];
        }
        GraphicsResult vertexResult = renderer.Pipeline.LockVertexBuffer(_vertexBuffer, ref _vertexBase, (uint)maxVertices, out _vertexMemory);
        GraphicsResult indexResult = renderer.Pipeline.LockIndexBuffer(RenderPipeline.SpecialId, ref _indexBase, (uint)maxIndices, out _indexMemory);
        return vertexResult >= 0 && indexResult >= 0;
    }

    public ushort AddVertex(float x, float y, float z, uint color, float u, float v)
    {
        if (_vertexCount < _vertexLimit)
        {
            _vertices[_vertexCount] = new FxVertex { X = x, Y = y, Z = z, Color = color, U = u, V = v };
            return _vertexCount++;
        }
        _vertexCount = (ushort)(_vertexLimit + 1);
        return (ushort)_vertexLimit;
    }

    public void AddTriangle(ushort corner0, ushort corner1, ushort corner2)
    {
        if (_indexCount + 3 <= _indexLimit)
        {
            _indices[_indexCount] = corner0;
            _indices[_indexCount + 1] = corner1;
            _indices[_indexCount + 2] = corner2;
            _indexCount += 3;
        }
    }

    public void AddQuad(ushort corner0, ushort corner1, ushort corner2, ushort corner3)
    {
        if (_indexCount + 6 <= _indexLimit)
        {
            _indices[_indexCount] = corner0;
            _indices[_indexCount + 1] = corner1;
            _indices[_indexCount + 2] = corner2;
            _indices[_indexCount + 3] = corner2;
            _indices[_indexCount + 4] = corner1;
            _indices[_indexCount + 5] = corner3;
            _indexCount += 6;
        }
    }

    public int End()
    {
        if (!_locked)
        {
            Log.Error("FxDrawBatch.End called before Begin");
            return 0;
        }
        RenderPipeline pipeline = renderer.Pipeline;
        int written = Math.Min(_vertexCount, _vertexLimit);
        if (!_vertexMemory.IsEmpty)
        {
            _vertices.AsSpan(0, written).CopyTo(VertexMemory.AsVertices<FxVertex>(_vertexMemory, written));
        }
        if (!_indexMemory.IsEmpty)
        {
            _indices.AsSpan(0, _indexCount).CopyTo(_indexMemory.Span);
        }
        pipeline.UnlockVertexBuffer(_vertexBuffer);
        pipeline.UnlockIndexBuffer(RenderPipeline.SpecialId);
        _vertexMemory = default;
        _indexMemory = default;

        if (_vertexLimit < _vertexCount)
        {
            Log.Error("MORE vertices submitted to vertex buffer, than requested at lock\n");
            _indexCount = 0;
        }
        if (_indexLimit < _indexCount)
        {
            Log.Error("MORE indices submitted to vertex buffer, than requested at lock\n");
            _indexCount = 0;
        }
        _locked = false;
        return _indexCount;
    }

    public void Draw()
    {
        if (_locked)
        {
            Log.Error("FxDrawBatch.End must be called before FxDrawBatch.Draw");
            return;
        }
        RenderPipeline pipeline = renderer.Pipeline;
        if (pipeline.SelectVertexBuffer(_vertexBuffer) >= 0 && pipeline.SelectIndexBuffer(RenderPipeline.SpecialId, _vertexBase) >= 0)
        {
            pipeline.DrawSelected(_primitiveType, _indexBase, _indexCount);
        }
    }
}
