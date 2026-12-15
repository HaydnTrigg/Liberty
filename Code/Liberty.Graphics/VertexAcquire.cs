using System;
using Liberty.Platform;

namespace Liberty.Graphics;

public struct VertexAcquire
{
    public uint VertexBuffer;
    public VertexFormat VertexFormat;
    public uint Offset;

    public Memory<byte> Data;

    public readonly Span<T> Locked<T>(int count) where T : unmanaged => VertexMemory.AsVertices<T>(Data, count);
}
