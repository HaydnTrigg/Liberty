using System;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;

namespace Liberty.Rendering.Interop;

internal static unsafe class PipelineAccess
{
    public static GraphicsResult LockVertices(RenderPipeline pipeline, uint buffer, uint count, ref uint start, out nint memory)
    {
        GraphicsResult result;
        void* data;
        fixed (uint* first = &start)
        {
            result = pipeline.LockVertexBuffer(buffer, first, count, out data);
        }
        memory = (nint)data;
        return result;
    }

    public static GraphicsResult LockIndices(RenderPipeline pipeline, uint count, ref uint start, out nint memory)
    {
        GraphicsResult result;
        void* data;
        fixed (uint* first = &start)
        {
            result = pipeline.LockIndexBuffer(RenderPipeline.SpecialId, first, count, out data);
        }
        memory = (nint)data;
        return result;
    }

    public static void Write<T>(nint memory, ReadOnlySpan<T> items) where T : unmanaged =>
        items.CopyTo(new Span<T>((void*)memory, items.Length));

    public static GraphicsResult SetModelView(RenderPipeline pipeline, in Transform transform) => pipeline.SetModelView(transform);

    public static GraphicsResult SetWorld(RenderPipeline pipeline, in Transform transform) => pipeline.SetWorld(transform);

    public static GraphicsResult SetView(RenderPipeline pipeline, in Transform transform) => pipeline.SetView(transform);

    public static GraphicsResult LockIndices(RenderPipeline pipeline, uint buffer, uint count, ref uint start, out nint memory)
    {
        GraphicsResult result;
        void* data;
        fixed (uint* first = &start)
        {
            result = pipeline.LockIndexBuffer(buffer, first, count, out data);
        }
        memory = (nint)data;
        return result;
    }

    public static Span<T> Locked<T>(nint memory, int count) where T : unmanaged => new((void*)memory, count);

    public static nint Memory(in VertexAcquire acquired) => (nint)acquired.Data;

    public static GraphicsResult AcquireVertices(RenderPipeline pipeline, VertexBufferDescription vertices, int start, int count, out VertexAcquire acquired)
    {
        GraphicsResult result = pipeline.AcquireVertexBuffer(vertices.Format, (uint)count, out acquired);
        if (result == GraphicsResult.Ok)
        {
            CopyVertices(acquired, vertices, start, count);
            pipeline.ReleaseVertexBuffer(acquired.VertexBuffer);
        }
        return result;
    }

    public static Span<byte> CopyVertices(in VertexAcquire acquired, VertexBufferDescription vertices, int start, int count)
    {
        int size = VertexFormat.Size(acquired.VertexFormat);
        Span<byte> memory = new((byte*)acquired.Data - start * size, (start + count) * size);
        vertices.Copy(memory, acquired.VertexFormat, start, count);
        return memory[(start * size)..];
    }

    public static GraphicsResult DrawIndexed(RenderPipeline pipeline, uint type, uint buffer, uint baseVertex, uint vertexCount, ReadOnlySpan<ushort> indices) =>
        pipeline.DrawIndexedVertexBuffer(type, buffer, baseVertex, vertexCount, indices, (uint)indices.Length);

    public static GraphicsResult SetTextureTransform(RenderPipeline pipeline, uint stage, ReadOnlySpan<float> matrix)
    {
        fixed (float* values = matrix)
        {
            return pipeline.SetTextureTransform(stage, values);
        }
    }
}
