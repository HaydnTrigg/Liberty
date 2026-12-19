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
    private PipelineVertexBuffer _vertexBuffer = PipelineVertexBuffer.None;
    private PipelineIndexBuffer _indexBuffer = PipelineIndexBuffer.None;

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
        _vertexBuffer.Dispose();
        _vertexBuffer = PipelineVertexBuffer.None;
    }

    public void DestroyIndexBuffer()
    {
        _indexBuffer.Dispose();
        _indexBuffer = PipelineIndexBuffer.None;
    }

    public bool PrepareVertexBuffer()
    {
        if (_vertexBuffer != PipelineVertexBuffer.None)
        {
            return true;
        }
        int stride = _vertexFormat.Size();
        byte[] vertices = new byte[_vertexCount * stride];
        int offset = 0;
        foreach (VMeshEntry mesh in _meshes)
        {
            int count = mesh.Data.VertexCount;
            mesh.Describe(0, count).Copy(vertices.AsSpan(offset * stride), _vertexFormat, 0, count);
            offset += count;
        }
        _vertexBuffer = pipeline.CreateVertexBuffer<byte>(_vertexFormat, vertices);
        offset = 0;
        foreach (VMeshEntry mesh in _meshes)
        {
            mesh.VertexBuffer = new MaterialVertexBuffer(_vertexBuffer, (uint)offset);
            offset += mesh.Data.VertexCount;
        }
        return _vertexBuffer != PipelineVertexBuffer.None;
    }

    public bool PrepareIndexBuffer()
    {
        if (_indexBuffer != PipelineIndexBuffer.None)
        {
            return true;
        }
        ushort[] indices = new ushort[_indexCount];
        int written = 0;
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
                        indices[written++] = (ushort)(data.Indices[source++] + group.StartVertex);
                    }
                }
            }
            else
            {
                data.Indices.CopyTo(indices.AsSpan(written));
                written += data.Indices.Length;
            }
        }
        _indexBuffer = pipeline.CreateIndexBuffer(indices);
        uint baseIndex = 0;
        foreach (VMeshEntry mesh in _meshes)
        {
            mesh.IndexBuffer = new MaterialIndexBuffer(_indexBuffer, baseIndex);
            baseIndex += (uint)mesh.Data.Indices.Length;
        }
        return _indexBuffer != PipelineIndexBuffer.None;
    }
}
