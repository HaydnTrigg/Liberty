using System;
using Liberty.Graphics.Interop;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Resources;

internal sealed class GeometryBuffer : IDisposable
{
    private readonly GraphicsDevice device;
    private ID3D11Buffer? buffer;
    private ushort[]? indices;
    private uint ring;
    private bool locked;
    private Memory<byte> lockedBytes;
    private uint lockStart;
    private uint lockCount;
    private bool lockDiscards;
    private byte[]? staging;
    private byte[]? contents;
    private bool lockedBefore;
    private byte[]? copy;

    public GeometryBuffer(GraphicsDevice device, bool isIndexBuffer, bool dynamic)
    {
        this.device = device;
        IsIndexBuffer = isIndexBuffer;
        IsDynamic = dynamic;
    }

    public bool IsIndexBuffer { get; }

    public bool IsDynamic { get; }

    public VertexFormat VertexFormat { get; private set; }

    public int Stride { get; private set; }

    public uint Count { get; private set; }

    public bool HasMemory => buffer != null;

    public ID3D11Buffer? Buffer => buffer;

    public bool IsLocked => locked;

    public Memory<byte> LockedVertices => locked && !IsIndexBuffer ? lockedBytes : default;

    public Memory<ushort> LockedIndices => locked && IsIndexBuffer ? indices.AsMemory((int)lockStart) : default;

    public ReadOnlySpan<ushort> Indices => indices;

    public ReadOnlySpan<byte> CopiedVertex(uint index) =>
        copy == null || index >= Count ? default : copy.AsSpan((int)index * Stride, Stride);

    public void KeepCopy()
    {
        if (!locked || IsIndexBuffer)
        {
            return;
        }
        copy ??= new byte[Count * Stride];
        lockedBytes.Span[..((int)lockCount * Stride)].CopyTo(copy.AsSpan((int)lockStart * Stride));
    }

    public bool Create(VertexFormat vertexFormat, uint count)
    {
        if (HasMemory && count == Count && vertexFormat == VertexFormat)
        {
            return true;
        }
        Release();
        VertexFormat = vertexFormat;
        Count = count;
        Stride = IsIndexBuffer ? sizeof(ushort) : vertexFormat.Size();
        ring = 0;
        lockedBefore = false;
        uint length = (uint)Stride * count;
        if (length == 0)
        {
            return false;
        }

        BufferDescription description = new()
        {
            ByteWidth = length,
            Usage = IsDynamic ? Usage.Dynamic : Usage.Default,
            BindFlags = IsIndexBuffer ? BindFlags.IndexBuffer : BindFlags.VertexBuffer,
            CpuAccessFlags = IsDynamic ? CpuAccessFlags.Write : CpuAccessFlags.None,
        };
        if (!HResult.Check(device.Device.CreateBuffer(description, out buffer), $"CreateBuffer({length} bytes)"))
        {
            return false;
        }
        if (IsIndexBuffer)
        {
            indices = new ushort[count];
        }
        else if (IsDynamic)
        {
            staging = new byte[length];
        }
        return true;
    }

    public bool Lock(uint start, uint count, out uint startAt)
    {
        startAt = 0;
        if (!HasMemory || locked)
        {
            return false;
        }
        if (count > Count)
        {
            Log.Warning($"{(IsIndexBuffer ? "index" : "vertex")} buffer at {Count} elements too small to hold requested locked {count}");
            return false;
        }

        lockDiscards = false;
        if (IsDynamic)
        {
            if (ring + count <= Count)
            {
                start = ring;
            }
            else
            {
                start = 0;
                lockDiscards = true;
            }
        }
        else if ((ulong)start + count > Count)
        {
            return false;
        }

        if (IsIndexBuffer)
        {
            lockedBytes = default;
        }
        else if (IsDynamic)
        {
            lockedBytes = staging.AsMemory((int)(start * Stride));
        }
        else
        {
            if (contents == null && lockedBefore)
            {
                contents = ReadContents();
            }
            lockedBefore = true;
            lockedBytes = contents != null ? contents.AsMemory((int)(start * Stride)) : new byte[count * Stride];
        }

        locked = true;
        lockStart = start;
        lockCount = count;
        ring = start + count;
        startAt = start;
        return true;
    }

    public bool Unlock()
    {
        if (!HasMemory || !locked)
        {
            return false;
        }
        int bytes = (int)lockCount * Stride;
        if (IsIndexBuffer)
        {
            Write<ushort>(indices.AsSpan((int)lockStart, (int)lockCount), bytes);
        }
        else
        {
            Write<byte>(lockedBytes.Span[..bytes], bytes);
        }
        locked = false;
        lockedBytes = default;
        return true;
    }

    private byte[]? ReadContents()
    {
        uint length = (uint)Stride * Count;
        BufferDescription description = new() { ByteWidth = length, Usage = Usage.Staging, CpuAccessFlags = CpuAccessFlags.Read };
        if (!HResult.Check(device.Device.CreateBuffer(description, out ID3D11Buffer? created), "CreateBuffer(vertex buffer read back)"))
        {
            return null;
        }
        using ID3D11Buffer readBack = created!;
        device.Context.CopyResource(readBack, buffer!);
        byte[] result = new byte[length];
        if (!HResult.Check(device.Context.Read(readBack, 0, (int)length, 1, result), "Map(vertex buffer read back)"))
        {
            return null;
        }
        return result;
    }

    private void Write<T>(ReadOnlySpan<T> elements, int bytes) where T : unmanaged
    {
        uint offset = lockStart * (uint)Stride;
        if (bytes == 0)
        {
            return;
        }
        if (IsDynamic)
        {
            HResult.Check(device.Context.Write(buffer!, lockDiscards ? MapType.WriteDiscard : MapType.WriteNoOverwrite, offset, elements),
                IsIndexBuffer ? "Map(index buffer)" : "Map(vertex buffer)");
            return;
        }
        device.Context.UpdateBuffer(buffer!, offset, elements);
    }

    public void Release()
    {
        if (locked)
        {
            Unlock();
        }
        buffer?.Dispose();
        buffer = null;
        indices = null;
        contents = null;
        staging = null;
        copy = null;
    }

    public void Dispose() => Release();
}
