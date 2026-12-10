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

    public bool CreateArchetype(nint archetype, UtfArchive archive, UtfEntry directory)
    {
        if (MeshFile.Directory(directory, DirectoryName) is not UtfEntry wireDirectory)
        {
            return false;
        }
        if (VWireData.Read(wireDirectory) is not VWireData data)
        {
            Log.Error("couldnt load vmeshwire persistant wire_data; bad version?");
            return false;
        }
        archetypes[archetype] = new VMeshWireframe(pipeline, library, data);
        return true;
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

        if (PipelineAccess.LockIndices(pipeline, indexCount, ref startIndex, out nint memory) >= 0)
        {
            PipelineAccess.Write<ushort>(memory, Data.Indices);
            pipeline.UnlockIndexBuffer(RenderPipeline.SpecialId);
        }
        pipeline.SelectIndexBuffer(RenderPipeline.SpecialId, baseVertex + Data.StartVertex);
        pipeline.DrawSelected(D3D8Values.PrimitiveLineList, 0, Data.VertexRange, startIndex, indexCount);
    }
}
