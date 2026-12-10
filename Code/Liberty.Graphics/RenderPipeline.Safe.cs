using System;
using System.Buffers;
using System.Runtime.InteropServices;
using Liberty.Platform;

namespace Liberty.Graphics;

public sealed unsafe partial class RenderPipeline
{
    public GraphicsResult SetTransform(TransformKind which, ReadOnlySpan<float> transform)
    {
        fixed (float* values = Checked(transform, 12))
        {
            return SetTransform(which, values);
        }
    }

    public GraphicsResult SetProjection(ReadOnlySpan<float> matrix)
    {
        fixed (float* values = Checked(matrix, 16))
        {
            return SetProjection(values);
        }
    }

    public GraphicsResult GetProjection(Span<float> matrix)
    {
        fixed (float* values = Checked(matrix, 16))
        {
            return GetProjection(values);
        }
    }

    public GraphicsResult Draw<T>(uint type, uint vertexFormat, ReadOnlySpan<T> vertices, uint vertexCount) where T : unmanaged
    {
        fixed (T* first = vertices)
        {
            return Draw(type, vertexFormat, first, vertexCount);
        }
    }

    public GraphicsResult DrawIndexed<T>(uint type, uint vertexFormat, ReadOnlySpan<T> vertices, uint vertexCount, ReadOnlySpan<ushort> indices,
        uint indexCount) where T : unmanaged
    {
        fixed (T* first = vertices)
        fixed (ushort* firstIndex = Checked(indices, (int)indexCount))
        {
            return DrawIndexed(type, vertexFormat, first, vertexCount, firstIndex, indexCount);
        }
    }

    public GraphicsResult DrawIndexedVertexBuffer(uint type, uint vertexBuffer, uint baseVertex, uint vertexCount, ReadOnlySpan<ushort> indices,
        uint indexCount)
    {
        fixed (ushort* first = Checked(indices, (int)indexCount))
        {
            return DrawIndexedVertexBuffer(type, vertexBuffer, baseVertex, vertexCount, first, indexCount);
        }
    }

    public GraphicsResult LockIndexBuffer(uint id, ref uint start, uint count, out Span<ushort> indices)
    {
        fixed (uint* at = &start)
        {
            GraphicsResult result = LockIndexBuffer(id, at, count, out void* data);
            indices = result == GraphicsResult.Ok ? new Span<ushort>(data, (int)count) : default;
            return result;
        }
    }

    public GraphicsResult CopyIndices(uint id, ref uint start, ReadOnlySpan<ushort> indices, uint count)
    {
        GraphicsResult result = LockIndexBuffer(id, ref start, count, out Span<ushort> locked);
        if (result != GraphicsResult.Ok)
        {
            return result;
        }
        indices[..(int)count].CopyTo(locked);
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
        if (GetVertexBuffer(vertexBuffer, out uint vertexFormat, out _, out void* locked) != GraphicsResult.Ok)
        {
            return GraphicsResult.Invalid;
        }
        int stride = VertexFormat.Size(vertexFormat);
        uint start = offset;
        byte* data;
        if (locked != null)
        {
            data = (byte*)locked + start * stride;
        }
        else
        {
            if (LockVertexBuffer(vertexBuffer, &start, count, out void* lockedNow) != GraphicsResult.Ok)
            {
                Log.Warning("copy_vertices: the vertex buffer could not be locked");
                return GraphicsResult.Failed;
            }
            data = (byte*)lockedNow;
        }
        vertices.Copy(new Span<byte>(data - startVertex * stride, (int)((startVertex + count) * stride)), vertexFormat, (int)startVertex, (int)count);
        if (locked == null)
        {
            UnlockVertexBuffer(vertexBuffer);
        }
        offset = start;
        return GraphicsResult.Ok;
    }

    public GraphicsResult SetTextureLevel(uint id, uint subsurface, int width, int height, int stride, PixelFormat format, ReadOnlySpan<byte> pixels,
        ReadOnlySpan<byte> alpha, ReadOnlySpan<byte> palette)
    {
        fixed (byte* pixelBytes = pixels)
        fixed (byte* alphaBytes = alpha)
        fixed (byte* paletteBytes = palette)
        {
            return SetTextureLevel(id, subsurface, width, height, stride, format, pixelBytes, alpha.IsEmpty ? null : alphaBytes,
                palette.IsEmpty ? null : paletteBytes);
        }
    }

    private static ReadOnlySpan<T> Checked<T>(ReadOnlySpan<T> values, int count) =>
        values.Length >= count ? values : throw new ArgumentException($"{count} values are needed", nameof(values));

    private static Span<T> Checked<T>(Span<T> values, int count) =>
        values.Length >= count ? values : throw new ArgumentException($"{count} values are needed", nameof(values));
}

public unsafe partial struct LockedLevel
{
    public readonly Span<byte> Bytes
    {
        get
        {
            uint rows = PixelFormat >= PixelFormat.Dxt1 ? (Height + 3) / 4 : Height;
            return new Span<byte>(Pixels, (int)(Pitch * rows));
        }
    }
}

public unsafe partial struct VertexAcquire
{
    public readonly Span<T> Locked<T>(int count) where T : unmanaged => new(Data, count);
}

public readonly partial record struct VertexItem
{
    public static ReadOnlyMemory<byte> Bytes<T>(T[] items, int byteOffset) where T : unmanaged =>
        new ArrayBytes<T>(items).Memory[byteOffset..];

    private sealed unsafe class ArrayBytes<T>(T[] items) : MemoryManager<byte> where T : unmanaged
    {
        public override Span<byte> GetSpan() => MemoryMarshal.AsBytes(items.AsSpan());

        public override MemoryHandle Pin(int elementIndex = 0)
        {
            GCHandle handle = GCHandle.Alloc(items, GCHandleType.Pinned);
            return new MemoryHandle((byte*)handle.AddrOfPinnedObject() + elementIndex, handle, this);
        }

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
