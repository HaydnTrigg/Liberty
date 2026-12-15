using System;
using System.Collections.Generic;
using Liberty.Engine.Meshes;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshWireframe : IWireframe
{
    private readonly RenderPipeline _pipeline;
    private readonly VMeshLibrary _library;

    internal VMeshWireframe(RenderPipeline pipeline, VMeshLibrary library, VWireData data)
    {
        _pipeline = pipeline;
        _library = library;
        Data = data;
    }

    public VWireData Data { get; }

    public VMeshData? MeshData => _library.Find(Data.MeshCrc)?.Data;

    public void Draw()
    {
        VMeshEntry? mesh = _library.Find(Data.MeshCrc);
        if (mesh?.Group == null || mesh.Group.SelectVertexBuffer() < 0)
        {
            return;
        }

        uint baseVertex = mesh.VertexBuffer.BaseVertex;
        uint startIndex = 0;
        uint indexCount = (uint)Data.Indices.Length;

        if (_pipeline.LockIndexBuffer(RenderPipeline.SpecialId, ref startIndex, indexCount, out Memory<ushort> memory) >= 0)
        {
            Data.Indices.CopyTo(memory.Span);
            _pipeline.UnlockIndexBuffer(RenderPipeline.SpecialId);
        }
        _pipeline.SelectIndexBuffer(RenderPipeline.SpecialId, baseVertex + Data.StartVertex);
        _pipeline.DrawSelected(PrimitiveType.LineList, startIndex, indexCount);
    }
}
