using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Graphics.Interop;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Resources;

internal sealed class GeometryBuffer : IDisposable
{
    private readonly GraphicsDevice _device;
    private ID3D11Buffer? _buffer;
    private ushort[]? _indices;
    private uint _ring;
    private bool _locked;
    private Memory<byte> _lockedBytes;
    private uint _lockStart;
    private uint _lockCount;
    private bool _lockDiscards;
    private byte[]? _staging;
    private byte[]? _contents;
    private bool _lockedBefore;
    private byte[]? _copy;

    public GeometryBuffer(GraphicsDevice device, bool isIndexBuffer, bool dynamic)
    {
        _device = device;
        IsIndexBuffer = isIndexBuffer;
        IsDynamic = dynamic;
    }

    public bool IsIndexBuffer { get; }

    public bool IsDynamic { get; }

    public VertexFormat VertexFormat { get; private set; }

    public int Stride { get; private set; }

    public uint Count { get; private set; }

    [MemberNotNullWhen(true, nameof(_buffer))]
    public bool HasMemory => _buffer != null;

    public ID3D11Buffer? Buffer => _buffer;

    public bool IsLocked => _locked;

    public Memory<byte> LockedVertices => _locked && !IsIndexBuffer ? _lockedBytes : default;

    public Memory<ushort> LockedIndices => _locked && IsIndexBuffer ? _indices.AsMemory((int)_lockStart) : default;

    public ReadOnlySpan<ushort> Indices => _indices;

    public ReadOnlySpan<byte> CopiedVertex(uint index) =>
        _copy == null || index >= Count ? default : _copy.AsSpan((int)index * Stride, Stride);

    public void KeepCopy()
    {
        if (!_locked || IsIndexBuffer)
        {
            return;
        }
        _copy ??= new byte[Count * Stride];
        _lockedBytes.Span[..((int)_lockCount * Stride)].CopyTo(_copy.AsSpan((int)_lockStart * Stride));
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
        _ring = 0;
        _lockedBefore = false;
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
        if (!HResult.Check(_device.Device.CreateBuffer(description, out _buffer), $"CreateBuffer({length} bytes)"))
        {
            return false;
        }
        if (IsIndexBuffer)
        {
            _indices = new ushort[count];
        }
        else if (IsDynamic)
        {
            _staging = new byte[length];
        }
        return true;
    }

    public bool Lock(uint start, uint count, out uint startAt)
    {
        startAt = 0;
        if (!HasMemory || _locked)
        {
            return false;
        }
        if (count > Count)
        {
            Log.Warning($"{(IsIndexBuffer ? "index" : "vertex")} buffer at {Count} elements too small to hold requested locked {count}");
            return false;
        }

        _lockDiscards = false;
        if (IsDynamic)
        {
            if (_ring + count <= Count)
            {
                start = _ring;
            }
            else
            {
                start = 0;
                _lockDiscards = true;
            }
        }
        else if ((ulong)start + count > Count)
        {
            return false;
        }

        if (IsIndexBuffer)
        {
            _lockedBytes = default;
        }
        else if (IsDynamic)
        {
            _lockedBytes = _staging.AsMemory((int)(start * Stride));
        }
        else
        {
            if (_contents == null && _lockedBefore)
            {
                _contents = ReadContents(_buffer);
            }
            _lockedBefore = true;
            _lockedBytes = _contents != null ? _contents.AsMemory((int)(start * Stride)) : new byte[count * Stride];
        }

        _locked = true;
        _lockStart = start;
        _lockCount = count;
        _ring = start + count;
        startAt = start;
        return true;
    }

    public bool Unlock()
    {
        if (!HasMemory || !_locked)
        {
            return false;
        }
        int bytes = (int)_lockCount * Stride;
        if (IsIndexBuffer)
        {
            Write<ushort>(_buffer, _indices.AsSpan((int)_lockStart, (int)_lockCount), bytes);
        }
        else
        {
            Write<byte>(_buffer, _lockedBytes.Span[..bytes], bytes);
        }
        _locked = false;
        _lockedBytes = default;
        return true;
    }

    private byte[]? ReadContents(ID3D11Buffer buffer)
    {
        uint length = (uint)Stride * Count;
        BufferDescription description = new() { ByteWidth = length, Usage = Usage.Staging, CpuAccessFlags = CpuAccessFlags.Read };
        if (!HResult.Check(_device.Device.CreateBuffer(description, out ID3D11Buffer? created), "CreateBuffer(vertex buffer read back)") || created == null)
        {
            return null;
        }
        using ID3D11Buffer readBack = created;
        _device.Context.CopyResource(readBack, buffer);
        byte[] result = new byte[length];
        if (!HResult.Check(_device.Context.Read(readBack, 0, (int)length, 1, result), "Map(vertex buffer read back)"))
        {
            return null;
        }
        return result;
    }

    private void Write<T>(ID3D11Buffer buffer, ReadOnlySpan<T> elements, int bytes) where T : unmanaged
    {
        uint offset = _lockStart * (uint)Stride;
        if (bytes == 0)
        {
            return;
        }
        if (IsDynamic)
        {
            HResult.Check(_device.Context.Write(buffer, _lockDiscards ? MapType.WriteDiscard : MapType.WriteNoOverwrite, offset, elements),
                IsIndexBuffer ? "Map(index buffer)" : "Map(vertex buffer)");
            return;
        }
        _device.Context.UpdateBuffer(buffer, offset, elements);
    }

    public void Release()
    {
        if (_locked)
        {
            Unlock();
        }
        _buffer?.Dispose();
        _buffer = null;
        _indices = null;
        _contents = null;
        _staging = null;
        _copy = null;
    }

    public void Dispose() => Release();
}
