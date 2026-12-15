using System;
using System.Collections.Generic;
using Liberty.Engine.Meshes;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

internal sealed class VMeshBufferGroup(RenderPipeline pipeline)
{
    private readonly List<VMeshEntry> _meshes = [];
    private uint _vertexCount;
    private uint _indexCount;
    private VertexFormat _vertexFormat;
    private uint _vertexBuffer;
    private uint _indexBuffer;

    public bool IsEmpty => _meshes.Count == 0;

    public bool Add(VMeshEntry mesh)
    {
        if (mesh.Group == this)
        {
            return true;
        }
        VMeshData data = mesh.Data;
        if (_vertexFormat == VertexFormat.None)
        {
            _vertexFormat = data.VertexFormat;
        }
        if (_vertexFormat != data.VertexFormat)
        {
            return false;
        }
        _vertexCount += (uint)data.VertexCount;
        _indexCount += (uint)data.Indices.Length;
        mesh.Group?.Remove(mesh);
        mesh.Group = this;
        _meshes.Add(mesh);
        return true;
    }

    public void Remove(VMeshEntry mesh)
    {
        if (mesh.Group != this)
        {
            return;
        }
        _vertexCount -= (uint)mesh.Data.VertexCount;
        _indexCount -= (uint)mesh.Data.Indices.Length;
        if (!_meshes.Remove(mesh))
        {
            return;
        }
        mesh.Group = null;
        if (_meshes.Count == 0)
        {
            FreeBuffers();
        }
    }

    public void FreeBuffers()
    {
        _vertexFormat = VertexFormat.None;
        DestroyVertexBuffer();
        DestroyIndexBuffer();
    }

    public void DestroyVertexBuffer()
    {
        pipeline.DestroyVertexBuffer(_vertexBuffer);
        _vertexBuffer = 0;
    }

    public void DestroyIndexBuffer()
    {
        pipeline.DestroyIndexBuffer(_indexBuffer);
        _indexBuffer = 0;
    }

    public GraphicsResult SelectVertexBuffer()
    {
        GraphicsResult result = pipeline.SelectVertexBuffer(_vertexBuffer);
        if (result >= 0)
        {
            return result;
        }

        DestroyVertexBuffer();
        result = pipeline.CreateVertexBuffer(_vertexFormat, _vertexCount, dynamic: false, out _vertexBuffer);
        if (result < 0)
        {
            return result;
        }
        uint start = 0;
        if (pipeline.LockVertexBuffer(_vertexBuffer, ref start, _vertexCount, out Memory<byte> memory) >= 0)
        {
            int stride = _vertexFormat.Size();
            Span<byte> locked = memory.Span[..((int)_vertexCount * stride)];
            uint offset = 0;
            foreach (VMeshEntry mesh in _meshes)
            {
                int count = mesh.Data.VertexCount;
                mesh.Describe(0, count).Copy(locked[((int)offset * stride)..], _vertexFormat, 0, count);
                mesh.VertexBuffer = new MaterialVertexBuffer(_vertexBuffer, offset);
                offset += (uint)count;
            }
            pipeline.UnlockVertexBuffer(_vertexBuffer);
        }
        return pipeline.SelectVertexBuffer(_vertexBuffer);
    }

    public GraphicsResult SelectIndexBuffer(uint baseVertex)
    {
        GraphicsResult result = pipeline.SelectIndexBuffer(_indexBuffer, baseVertex);
        if (result >= 0)
        {
            return result;
        }

        DestroyIndexBuffer();
        result = pipeline.CreateIndexBuffer(_indexCount, dynamic: false, out _indexBuffer);
        if (result < 0)
        {
            return result;
        }
        uint start = 0;
        if (pipeline.LockIndexBuffer(_indexBuffer, ref start, _indexCount, out Memory<ushort> memory) >= 0)
        {
            Span<ushort> destination = memory.Span[..(int)_indexCount];
            int written = 0;
            uint baseIndex = 0;
            foreach (VMeshEntry mesh in _meshes)
            {
                VMeshData data = mesh.Data;
                if (data.HasGroupIndices)
                {
                    int source = 0;
                    foreach (VMeshGroup group in data.Groups)
                    {
                        for (int index = 0; index < group.IndexCount; index++)
                        {
                            destination[written++] = (ushort)(data.Indices[source++] + group.StartVertex);
                        }
                    }
                }
                else
                {
                    data.Indices.CopyTo(destination[written..]);
                    written += data.Indices.Length;
                }
                mesh.IndexBuffer = new MaterialIndexBuffer(_indexBuffer, baseIndex);
                baseIndex += (uint)data.Indices.Length;
            }
            pipeline.UnlockIndexBuffer(_indexBuffer);
        }
        return pipeline.SelectIndexBuffer(_indexBuffer, baseVertex);
    }
}
