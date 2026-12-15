using System;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Interop;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Characters;

public sealed class DeformableGraphics : IDeformableGraphics
{
    private const VertexFormat DeformableVertexFormat = VertexFormat.Xyz | VertexFormat.Normal | VertexFormat.Texture1;

    private sealed class PartBuffers
    {
        public uint Vertices;
        public uint Indices;
    }

    private static RenderPipeline Pipeline => RenderHost.Pipeline;

    private static PartBuffers Buffers(DeformablePart part) => (PartBuffers)(part.GraphicsState ??= new PartBuffers());

    public IMaterial? FindMaterial(uint crc) => RenderHost.Batcher.FindMaterial(crc);

    public bool ViewSpaceLights => Pipeline.GetPipelineState(PipelineState.ViewSpaceLights, out uint value) != GraphicsResult.Ok || value != 0;

    public void SetModelView(in Transform modelView) => Pipeline.SetModelView(modelView);

    public void SetWorld(in Transform world) => Pipeline.SetWorld(world);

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
            if (pipeline.CreateVertexBuffer(DeformableVertexFormat, (uint)part.Vertices.Length, dynamic: false, out buffers.Vertices) != GraphicsResult.Ok)
            {
                return;
            }
        }

        uint start = 0;
        if (pipeline.LockVertexBuffer(buffers.Vertices, ref start, (uint)count, out Memory<byte> data) == GraphicsResult.Ok)
        {
            part.Vertices.AsSpan(0, count).CopyTo(VertexMemory.AsVertices<DfmVertex>(data, count));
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
            if (pipeline.CreateIndexBuffer((uint)part.Indices.Length, dynamic: false, out buffers.Indices) != GraphicsResult.Ok)
            {
                return;
            }
        }

        uint start = 0;
        if (pipeline.LockIndexBuffer(buffers.Indices, ref start, (uint)count, out Memory<ushort> data) == GraphicsResult.Ok)
        {
            part.Indices.AsSpan(0, count).CopyTo(data.Span);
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
        context.VertexBuffer = new MaterialVertexBuffer(buffers.Vertices, 0);
        context.IndexBuffer = new MaterialIndexBuffer(buffers.Indices, 0);
        material.Apply(context);
        material.Render(context, PrimitiveType.TriangleList, minVertex, vertexCount, startIndex, indexCount, new DrawOptions { Prebound = true });
        material.Unapply(context);
    }

    public void DrawRigidPart() =>
        Log.Once(LogSeverity.Warning, "Deformable.RigidPart", "Deformable: a rigid part (a VMesh of a deformable) is not drawn");

    public Visibility RenderInstance(IRenderCamera camera, int instance, float lodFraction, Meshes.RenderOptions options, IMaterial? material) =>
        RenderHost.Renderer.RenderInstance(camera, instance, lodFraction, options, null, material);
}
