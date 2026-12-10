using Liberty.Engine.Cameras;
using System;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Interop;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Characters;

public sealed unsafe class DeformableGraphics : IDeformableGraphics
{
    private const uint VertexFormat = 0x002 | 0x010 | 0x100;

    private const uint TriangleList = 4;

    private sealed class PartBuffers
    {
        public uint Vertices;
        public uint Indices;
    }

    private static RenderPipeline Pipeline => RenderHost.Pipeline;

    private static PartBuffers Buffers(DeformablePart part) => (PartBuffers)(part.GraphicsState ??= new PartBuffers());

    public IMaterial? FindMaterial(string name, uint crc) => RenderHost.Batcher.FindMaterial(crc);

    public bool ViewSpaceLights => Pipeline.GetPipelineState(PipelineState.ViewSpaceLights, out uint value) != GraphicsResult.Ok || value != 0;

    public void SetModelView(in Transform modelView) => PipelineAccess.SetModelView(Pipeline, modelView);

    public void SetWorld(in Transform world) => PipelineAccess.SetWorld(Pipeline, world);

    public void SetWorld(int index, in Transform world)
    {
        Transform value = world;
        Pipeline.SetWorldN((uint)index, (float*)&value);
    }

    public bool SelectVertices(DeformablePart part)
    {
        PartBuffers buffers = Buffers(part);
        return Pipeline.IsVertexBuffer(buffers.Vertices) == GraphicsResult.Ok && Pipeline.SelectVertexBuffer(buffers.Vertices) == GraphicsResult.Ok;
    }

    public void UpdateVertices(DeformablePart part, int count)
    {
        RenderPipeline pipeline = Pipeline;
        PartBuffers buffers = Buffers(part);
        if (pipeline.IsVertexBuffer(buffers.Vertices) != GraphicsResult.Ok)
        {
            pipeline.DestroyVertexBuffer(buffers.Vertices);
            if (pipeline.CreateVertexBuffer(VertexFormat, (uint)part.Vertices.Length, 0, out buffers.Vertices) != GraphicsResult.Ok)
            {
                return;
            }
        }

        uint start = 0;
        if (pipeline.LockVertexBuffer(buffers.Vertices, &start, (uint)count, out void* data) == GraphicsResult.Ok)
        {
            part.Vertices.AsSpan(0, count).CopyTo(new Span<DfmVertex>(data, count));
            pipeline.UnlockVertexBuffer(buffers.Vertices);
        }
    }

    public bool SelectIndices(DeformablePart part)
    {
        PartBuffers buffers = Buffers(part);
        return Pipeline.IsIndexBuffer(buffers.Indices) == GraphicsResult.Ok && Pipeline.SelectIndexBuffer(buffers.Indices, 0) == GraphicsResult.Ok;
    }

    public void UpdateIndices(DeformablePart part, int count)
    {
        RenderPipeline pipeline = Pipeline;
        PartBuffers buffers = Buffers(part);
        if (pipeline.IsIndexBuffer(buffers.Indices) != GraphicsResult.Ok)
        {
            pipeline.DestroyIndexBuffer(buffers.Indices);
            if (pipeline.CreateIndexBuffer((uint)part.Indices.Length, 0, out buffers.Indices) != GraphicsResult.Ok)
            {
                return;
            }
        }

        uint start = 0;
        if (pipeline.LockIndexBuffer(buffers.Indices, &start, (uint)count, out void* data) == GraphicsResult.Ok)
        {
            part.Indices.AsSpan(0, count).CopyTo(new Span<ushort>(data, count));
            pipeline.UnlockIndexBuffer(buffers.Indices);
        }
    }

    public void ReleaseBuffers(DeformablePart part)
    {
        if (part.GraphicsState is PartBuffers buffers)
        {
            Pipeline.DestroyVertexBuffer(buffers.Vertices);
            Pipeline.DestroyIndexBuffer(buffers.Indices);
        }
        part.GraphicsState = null;
    }

    public void DrawFaceGroup(DeformablePart part, IMaterial material, MaterialContext context, int minVertex, int vertexCount, int startIndex,
        int indexCount)
    {
        PartBuffers buffers = Buffers(part);
        context.VertexBuffer = new MaterialVertexBuffer(buffers.Vertices, VertexFormat, 0);
        context.IndexBuffer = new MaterialIndexBuffer(buffers.Indices, 0);
        material.Apply(context);
        material.Render(context, TriangleList, minVertex, vertexCount, startIndex, indexCount, MaterialRenderFlags.Prebound);
        material.Unapply(context);
    }

    public void DrawRigidPart(object part, IRenderCamera camera, int instance) =>
        Log.Once(LogSeverity.Warning, "Deformable.RigidPart", "Deformable: a rigid part (a VMesh of a deformable) is not drawn");

    public Visibility RenderInstance(IRenderCamera camera, int instance, float lodFraction, uint flags, IMaterial? material) =>
        RenderHost.Renderer.RenderInstance(camera, instance, lodFraction, flags, null, material);
}
