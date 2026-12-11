using System;
using System.Collections.Generic;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Interop;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshWire(IEngineServices engine, RenderPipeline pipeline, VMeshLibrary library)
{
    private const string DirectoryName = "VMeshWire";

    private readonly Dictionary<nint, VMeshWireframe> archetypes = [];

    public void CreateArchetype(nint archetype, UtfEntry directory)
    {
        if (MeshFile.Directory(directory, DirectoryName) is not UtfEntry wireDirectory)
        {
            return;
        }
        if (VWireData.Read(wireDirectory) is not VWireData data)
        {
            Log.Error("couldnt load vmeshwire persistant wire_data; bad version?");
            return;
        }
        archetypes[archetype] = new VMeshWireframe(pipeline, library, data);
    }

    public void DestroyArchetype(nint archetype) => archetypes.Remove(archetype);

    public VMeshWireframe? QueryArchetype(nint archetype) => archetypes.GetValueOrDefault(archetype);

    public VMeshWireframe? QueryInstance(nint instance)
    {
        nint archetype = engine.GetArchetype(instance);
        return archetype == -1 ? null : QueryArchetype(archetype);
    }
}

public sealed class VMeshWireframe : IWireframe
{
    private readonly RenderPipeline pipeline;
    private readonly VMeshLibrary library;

    internal VMeshWireframe(RenderPipeline pipeline, VMeshLibrary library, VWireData data)
    {
        this.pipeline = pipeline;
        this.library = library;
        Data = data;
    }

    public VWireData Data { get; }

    public VMeshData? MeshData => library.Find(Data.MeshCrc)?.Data;

    public void Draw()
    {
        VMeshEntry? mesh = library.Find(Data.MeshCrc);
        if (mesh?.Group == null || mesh.Group.SelectVertexBuffer() < 0)
        {
            return;
        }

        uint baseVertex = mesh.VertexBuffer.BaseVertex;
        uint startIndex = 0;
        uint indexCount = (uint)Data.Indices.Length;

        if (pipeline.LockIndexBuffer(RenderPipeline.SpecialId, ref startIndex, indexCount, out Memory<ushort> memory) >= 0)
        {
            Data.Indices.CopyTo(memory.Span);
            pipeline.UnlockIndexBuffer(RenderPipeline.SpecialId);
        }
        pipeline.SelectIndexBuffer(RenderPipeline.SpecialId, baseVertex + Data.StartVertex);
        pipeline.DrawSelected(D3D8Values.PrimitiveLineList, startIndex, indexCount);
    }
}
