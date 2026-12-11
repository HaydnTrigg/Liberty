using System;
using System.Buffers;
using System.Runtime.InteropServices;
using Liberty.Graphics.Resources;
using Liberty.Platform;

namespace Liberty.Graphics;

public sealed partial class RenderPipeline
{
    public GraphicsResult CopyIndices(uint id, ref uint start, ReadOnlySpan<ushort> indices, uint count)
    {
        GraphicsResult result = LockIndexBuffer(id, ref start, count, out Memory<ushort> locked);
        if (result != GraphicsResult.Ok)
        {
            return result;
        }
        indices[..(int)count].CopyTo(locked.Span);
        return UnlockIndexBuffer(id);
    }

    public GraphicsResult CopyVertices(uint id, ref uint offset, VertexBufferDescription vertices, uint startVertex, uint count)
    {
        if (id == 0)
        {
            return GraphicsResult.Invalid;
        }
        uint vertexBuffer = id;
        if (id == SpecialId && GetCopyVertexBuffer(vertices.Format, count, out vertexBuffer) != GraphicsResult.Ok)
        {
            return GraphicsResult.Failed;
        }
        GeometryBuffer? buffer = device != null ? VertexBufferOf(vertexBuffer) : null;
        if (buffer == null || !buffer.HasMemory)
        {
            return GraphicsResult.Invalid;
        }
        VertexFormat vertexFormat = buffer.VertexFormat;
        int stride = vertexFormat.Size();
        uint start = offset;
        bool lockedBefore = buffer.IsLocked;
        Span<byte> data;
        if (lockedBefore)
        {
            data = buffer.LockedVertices.Span[(int)(start * stride)..];
        }
        else
        {
            if (LockVertexBuffer(vertexBuffer, ref start, count, out Memory<byte> lockedNow) != GraphicsResult.Ok)
            {
                Log.Warning("copy_vertices: the vertex buffer could not be locked");
                return GraphicsResult.Failed;
            }
            data = lockedNow.Span;
        }
        vertices.CopyTo(data, vertexFormat, (int)startVertex, (int)count);
        if (!lockedBefore)
        {
            UnlockVertexBuffer(vertexBuffer);
        }
        offset = start;
        return GraphicsResult.Ok;
    }
}

public readonly partial record struct VertexItem
{
    public static ReadOnlyMemory<byte> Bytes<T>(T[] items, int byteOffset) where T : unmanaged =>
        new ArrayBytes<T>(items).Memory[byteOffset..];

    private sealed class ArrayBytes<T>(T[] items) : MemoryManager<byte> where T : unmanaged
    {
        public override Span<byte> GetSpan() => MemoryMarshal.AsBytes(items.AsSpan());

        public override MemoryHandle Pin(int elementIndex = 0) => throw new NotSupportedException("vertex bytes are read as a span");

        public override void Unpin()
        {
        }

        protected override void Dispose(bool disposing)
        {
        }
    }
}

public static class PixelFormatExtensions
{
    public static uint BitsPerPixel(this PixelFormat format) =>
        format > PixelFormat.Unknown && format < PixelFormat.MaxUncompressed ?
            (uint)Resources.SurfaceFormats.Layout(Resources.SurfaceFormats.FromPixelFormat(format)).Bits : 0;
}
