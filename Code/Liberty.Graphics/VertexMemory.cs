using System;
using System.Runtime.InteropServices;

namespace Liberty.Graphics;

public static class VertexMemory
{
    public static Span<T> AsVertices<T>(Memory<byte> locked, int count) where T : unmanaged => MemoryMarshal.Cast<byte, T>(locked.Span)[..count];
}
