using System;
using System.Buffers;
using System.Runtime.InteropServices;

namespace Liberty.Graphics;

public readonly record struct VertexItem(ReadOnlyMemory<byte> Data, int Size, int Stride, ReadOnlyMemory<uint> Indices, int Count)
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

    internal ReadOnlySpan<byte> BytesOf(int vertex, bool indexed, int stride, int size)
    {
        int element = indexed ? (int)Indices.Span[vertex] : vertex;
        return Data.Span.Slice(element * stride, size);
    }
}
