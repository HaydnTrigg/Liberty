using System.Collections.Generic;
using Liberty.Engine.Meshes;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshWireframe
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
        if (mesh?.Group == null || !mesh.Group.PrepareVertexBuffer())
        {
            return;
        }

        _pipeline.DrawIndexedVertexBuffer(PrimitiveType.LineList, mesh.VertexBuffer.Handle, mesh.VertexBuffer.BaseVertex + Data.StartVertex, (uint)Data.VertexCount,
            Data.Indices, (uint)Data.Indices.Length);
    }
}
