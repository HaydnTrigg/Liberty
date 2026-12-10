using System;
using System.Runtime.InteropServices;
using Liberty.Graphics.Interop;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Resources;

internal sealed unsafe class GeometryBuffer : IDisposable
{
    private readonly GraphicsDevice device;
    private ComPtr<ID3D11Buffer> buffer;
    private ushort[]? indices;
    private uint ring;
    private byte* locked;
    private uint lockStart;
    private uint lockCount;
    private bool lockDiscards;
    private byte* staging;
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

    public uint VertexFormat { get; private set; }

    public int Stride { get; private set; }

    public uint Count { get; private set; }

    public bool HasMemory => !buffer.IsNull;

    public ID3D11Buffer* Buffer => buffer.Pointer;

    public byte* Locked => locked;

    public ReadOnlySpan<ushort> Indices => indices;

    public ReadOnlySpan<byte> CopiedVertex(uint index) =>
        copy == null || index >= Count ? default : copy.AsSpan((int)index * Stride, Stride);

    public void KeepCopy()
    {
        if (locked == null || IsIndexBuffer)
        {
            return;
        }
        copy ??= new byte[Count * Stride];
        new ReadOnlySpan<byte>(locked, (int)lockCount * Stride).CopyTo(copy.AsSpan((int)lockStart * Stride));
    }

    public bool Create(uint vertexFormat, uint count)
    {
        if (HasMemory && count == Count && vertexFormat == VertexFormat)
        {
            return true;
        }
        Release();
        VertexFormat = vertexFormat;
        Count = count;
        Stride = IsIndexBuffer ? sizeof(ushort) : Graphics.VertexFormat.Size(vertexFormat);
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
        ID3D11Buffer* created = null;
        if (!HResult.Check(device.Device->CreateBuffer(&description, null, &created), $"CreateBuffer({length} bytes)"))
        {
            return false;
        }
        buffer = new(created);
        if (IsIndexBuffer)
        {
            indices = GC.AllocateArray<ushort>((int)count, pinned: true);
        }
        return true;
    }

    public byte* Lock(uint start, uint count, out uint startAt)
    {
        startAt = 0;
        if (!HasMemory || locked != null)
        {
            return null;
        }
        if (count > Count)
        {
            Log.Warning($"{(IsIndexBuffer ? "index" : "vertex")} buffer at {Count} elements too small to hold requested locked {count}");
            return null;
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
            return null;
        }

        if (IsIndexBuffer)
        {
            locked = (byte*)Marshal.UnsafeAddrOfPinnedArrayElement(indices!, (int)start);
        }
        else if (IsDynamic)
        {
            MappedSubresource mapped;
            if (!HResult.Check(device.Context->Map(buffer.Pointer, 0, lockDiscards ? MapType.WriteDiscard : MapType.WriteNoOverwrite, 0, &mapped), "Map(vertex buffer)"))
            {
                return null;
            }
            locked = (byte*)mapped.Data + start * Stride;
        }
        else
        {
            if (contents == null && lockedBefore)
            {
                contents = ReadContents();
            }
            lockedBefore = true;
            if (contents != null)
            {
                locked = (byte*)Marshal.UnsafeAddrOfPinnedArrayElement(contents, (int)(start * Stride));
            }
            else
            {
                staging = (byte*)NativeMemory.Alloc(Math.Max(1u, count) * (uint)Stride);
                locked = staging;
            }
        }

        lockStart = start;
        lockCount = count;
        ring = start + count;
        startAt = start;
        return locked;
    }

    public bool Unlock()
    {
        if (!HasMemory || locked == null)
        {
            return false;
        }
        if (IsIndexBuffer)
        {
            fixed (ushort* source = &indices![lockStart])
            {
                Write((byte*)source);
            }
        }
        else if (IsDynamic)
        {
            device.Context->Unmap(buffer.Pointer, 0);
        }
        else
        {
            Write(locked);
            if (staging != null)
            {
                NativeMemory.Free(staging);
                staging = null;
            }
        }
        locked = null;
        return true;
    }

    private byte[]? ReadContents()
    {
        uint length = (uint)Stride * Count;
        BufferDescription description = new() { ByteWidth = length, Usage = Usage.Staging, CpuAccessFlags = CpuAccessFlags.Read };
        ID3D11Buffer* copy = null;
        if (!HResult.Check(device.Device->CreateBuffer(&description, null, &copy), "CreateBuffer(vertex buffer read back)"))
        {
            return null;
        }
        using ComPtr<ID3D11Buffer> copyPointer = new(copy);
        device.Context->CopyResource(copy, buffer.Pointer);
        MappedSubresource mapped;
        if (!HResult.Check(device.Context->Map(copy, 0, MapType.Read, 0, &mapped), "Map(vertex buffer read back)"))
        {
            return null;
        }
        byte[] result = GC.AllocateArray<byte>((int)length, pinned: true);
        new ReadOnlySpan<byte>(mapped.Data, (int)length).CopyTo(result);
        device.Context->Unmap(copy, 0);
        return result;
    }

    private void Write(byte* source)
    {
        uint offset = lockStart * (uint)Stride;
        uint length = lockCount * (uint)Stride;
        if (length == 0)
        {
            return;
        }
        if (IsDynamic)
        {
            MappedSubresource mapped;
            if (HResult.Check(device.Context->Map(buffer.Pointer, 0, lockDiscards ? MapType.WriteDiscard : MapType.WriteNoOverwrite, 0, &mapped), "Map(index buffer)"))
            {
                System.Buffer.MemoryCopy(source, (byte*)mapped.Data + offset, length, length);
                device.Context->Unmap(buffer.Pointer, 0);
            }
            return;
        }
        Box box = new() { Left = offset, Right = offset + length, Bottom = 1, Back = 1 };
        device.Context->UpdateSubresource(buffer.Pointer, 0, &box, source, 0, 0);
    }

    public void Release()
    {
        if (locked != null)
        {
            Unlock();
        }
        buffer.Dispose();
        indices = null;
        contents = null;
        copy = null;
    }

    public void Dispose() => Release();
}
