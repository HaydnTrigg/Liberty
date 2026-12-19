using System;
using System.Runtime.InteropServices;
using Liberty.Graphics.Interop;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Resources;

internal sealed class GeometryBuffer : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly ushort[] _indices;
    private byte[]? _copy;

    private GeometryBuffer(GraphicsDevice device, ID3D11Buffer buffer, VertexFormat vertexFormat, int stride, uint count)
    {
        _device = device;
        Buffer = buffer;
        VertexFormat = vertexFormat;
        Stride = stride;
        Count = count;
        _indices = vertexFormat == VertexFormat.None ? new ushort[count] : [];
    }

    public VertexFormat VertexFormat { get; }

    public int Stride { get; }

    public uint Count { get; }

    public ID3D11Buffer Buffer { get; }

    public ReadOnlySpan<ushort> Indices => _indices;

    public ReadOnlySpan<byte> CopiedVertex(uint index) =>
        _copy == null || index >= Count ? default : _copy.AsSpan((int)index * Stride, Stride);

    public static GeometryBuffer? Create<T>(GraphicsDevice device, VertexFormat vertexFormat, ReadOnlySpan<T> contents, bool keepCopy) where T : unmanaged
    {
        bool isIndexBuffer = vertexFormat == VertexFormat.None;
        int stride = isIndexBuffer ? sizeof(ushort) : vertexFormat.Size();
        uint length = (uint)MemoryMarshal.AsBytes(contents).Length;
        BufferDescription description = new()
        {
            ByteWidth = length,
            Usage = Usage.Default,
            BindFlags = isIndexBuffer ? BindFlags.IndexBuffer : BindFlags.VertexBuffer,
        };
        if (length == 0 || !HResult.Check(device.Device.CreateBuffer(description, out ID3D11Buffer? buffer), $"CreateBuffer({length} bytes)") || buffer == null)
        {
            Log.Warning($"Liberty.Graphics: a buffer of {length} bytes could not be made");
            return null;
        }
        GeometryBuffer created = new(device, buffer, vertexFormat, stride, length / (uint)stride);
        created.Update(contents, keepCopy);
        return created;
    }

    public void Update<T>(ReadOnlySpan<T> elements, bool keepCopy) where T : unmanaged
    {
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(elements);
        if (VertexFormat == VertexFormat.None)
        {
            MemoryMarshal.Cast<byte, ushort>(bytes).CopyTo(_indices);
        }
        else if (keepCopy)
        {
            _copy ??= new byte[Count * Stride];
            bytes.CopyTo(_copy);
        }
        _device.Context.UpdateBuffer(Buffer, 0, bytes);
    }

    public void Dispose() => Buffer.Dispose();
}
