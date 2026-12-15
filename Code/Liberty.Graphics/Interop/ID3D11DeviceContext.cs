using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed unsafe class ID3D11DeviceContext(nint pointer) : ComObject(pointer), IComObject<ID3D11DeviceContext>
{
    public static Guid Iid { get; } = new("c0bfa96c-e089-44fb-8eaf-26f8796190da");

    public static ID3D11DeviceContext Wrap(nint pointer) => new(pointer);

    public const uint ClearDepth = 0x1;

    public const uint ClearStencil = 0x2;

    public const uint AllSamples = 0xFFFFFFFF;

    private const int MaxBoundObjects = 16;

    private const int MaxRenderTargets = 8;

    private void SetObjects<T>(int slot, uint start, ReadOnlySpan<T?> objects) where T : ComObject
    {
        if (objects.Length > MaxBoundObjects)
        {
            throw new ArgumentException($"at most {MaxBoundObjects} objects", nameof(objects));
        }
        nint* pointers = stackalloc nint[MaxBoundObjects];
        Direct3D11.Pointers(objects, new Span<nint>(pointers, objects.Length));
        ((delegate* unmanaged[Stdcall]<nint, uint, uint, nint*, void>)Method(slot))(Pointer, start, (uint)objects.Length, pointers);
    }

    public void VSSetConstantBuffers(uint start, ReadOnlySpan<ID3D11Buffer?> buffers) => SetObjects(7, start, buffers);

    public void PSSetShaderResources(uint start, ReadOnlySpan<ID3D11ShaderResourceView?> views) => SetObjects(8, start, views);

    public void PSSetShader(ID3D11PixelShader? shader) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, void*, uint, void>)Method(9))(Pointer, shader?.Pointer ?? 0, null, 0);

    public void PSSetSamplers(uint start, ReadOnlySpan<ID3D11SamplerState?> samplers) => SetObjects(10, start, samplers);

    public void VSSetShader(ID3D11VertexShader? shader) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, void*, uint, void>)Method(11))(Pointer, shader?.Pointer ?? 0, null, 0);

    public void DrawIndexed(uint indexCount, uint startIndex, int baseVertex) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, uint, int, void>)Method(12))(Pointer, indexCount, startIndex, baseVertex);

    public void Draw(uint vertexCount, uint startVertex) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, uint, void>)Method(13))(Pointer, vertexCount, startVertex);

    private int Map(ComObject resource, uint subresource, MapType type, MappedSubresource* mapped) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, uint, MapType, uint, MappedSubresource*, int>)Method(14))(Pointer, resource.Pointer, subresource, type, 0, mapped);

    private void Unmap(ComObject resource, uint subresource) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, uint, void>)Method(15))(Pointer, resource.Pointer, subresource);

    public int Write<T>(ComObject buffer, MapType type, uint offset, ReadOnlySpan<T> values) where T : unmanaged
    {
        MappedSubresource mapped;
        int result = Map(buffer, 0, type, &mapped);
        if (result < 0)
        {
            return result;
        }
        values.CopyTo(new Span<T>((byte*)mapped.Data + offset, values.Length));
        Unmap(buffer, 0);
        return result;
    }

    public int Write<T>(ComObject buffer, in T value) where T : unmanaged => Write(buffer, MapType.WriteDiscard, 0, new ReadOnlySpan<T>(in value));

    public int Read(ComObject resource, uint subresource, int rowBytes, int rows, Span<byte> destination)
    {
        if (destination.Length < rowBytes * rows)
        {
            throw new ArgumentException("the rows' bytes", nameof(destination));
        }
        MappedSubresource mapped;
        int result = Map(resource, subresource, MapType.Read, &mapped);
        if (result < 0)
        {
            return result;
        }
        for (int row = 0; row < rows; row++)
        {
            new ReadOnlySpan<byte>((byte*)mapped.Data + (nint)row * mapped.RowPitch, rowBytes).CopyTo(destination.Slice(row * rowBytes, rowBytes));
        }
        Unmap(resource, subresource);
        return result;
    }

    public void PSSetConstantBuffers(uint start, ReadOnlySpan<ID3D11Buffer?> buffers) => SetObjects(16, start, buffers);

    public void IASetInputLayout(ID3D11InputLayout? layout) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, void>)Method(17))(Pointer, layout?.Pointer ?? 0);

    public void IASetVertexBuffer(uint slot, ID3D11Buffer? buffer, uint stride, uint offset)
    {
        nint pointer = buffer?.Pointer ?? 0;
        ((delegate* unmanaged[Stdcall]<nint, uint, uint, nint*, uint*, uint*, void>)Method(18))(Pointer, slot, 1, &pointer, &stride, &offset);
    }

    public void IASetIndexBuffer(ID3D11Buffer? buffer, DxgiFormat format, uint offset) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, DxgiFormat, uint, void>)Method(19))(Pointer, buffer?.Pointer ?? 0, format, offset);

    public void IASetPrimitiveTopology(PrimitiveTopology topology) =>
        ((delegate* unmanaged[Stdcall]<nint, PrimitiveTopology, void>)Method(24))(Pointer, topology);

    public void OMSetRenderTargets(ReadOnlySpan<ID3D11RenderTargetView?> views, ID3D11DepthStencilView? depthStencil)
    {
        if (views.Length > MaxRenderTargets)
        {
            throw new ArgumentException("at most 8 render targets", nameof(views));
        }
        nint* pointers = stackalloc nint[MaxRenderTargets];
        Direct3D11.Pointers(views, new Span<nint>(pointers, views.Length));
        ((delegate* unmanaged[Stdcall]<nint, uint, nint*, nint, void>)Method(33))(Pointer, (uint)views.Length, views.IsEmpty ? null : pointers,
            depthStencil?.Pointer ?? 0);
    }

    public void OMSetBlendState(ID3D11BlendState? state, uint sampleMask) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, float*, uint, void>)Method(35))(Pointer, state?.Pointer ?? 0, null, sampleMask);

    public void OMSetDepthStencilState(ID3D11DepthStencilState? state, uint stencilReference) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, uint, void>)Method(36))(Pointer, state?.Pointer ?? 0, stencilReference);

    public void RSSetState(ID3D11RasterizerState? state) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, void>)Method(43))(Pointer, state?.Pointer ?? 0);

    public void RSSetViewport(in Viewport viewport)
    {
        fixed (Viewport* value = &viewport)
        {
            ((delegate* unmanaged[Stdcall]<nint, uint, Viewport*, void>)Method(44))(Pointer, 1, value);
        }
    }

    public void CopySubresourceRegion(ComObject destination, uint destinationSubresource, ComObject source, uint sourceSubresource) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, uint, uint, uint, uint, nint, uint, Box*, void>)Method(46))(
            Pointer, destination.Pointer, destinationSubresource, 0, 0, 0, source.Pointer, sourceSubresource, null);

    public void CopyResource(ComObject destination, ComObject source) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, nint, void>)Method(47))(Pointer, destination.Pointer, source.Pointer);

    public void UpdateSubresource<T>(ComObject resource, uint subresource, ReadOnlySpan<T> values, uint rowPitch) where T : unmanaged
    {
        fixed (T* data = values)
        {
            ((delegate* unmanaged[Stdcall]<nint, nint, uint, Box*, void*, uint, uint, void>)Method(48))(
                Pointer, resource.Pointer, subresource, null, data, rowPitch, 0);
        }
    }

    public void UpdateBuffer<T>(ComObject buffer, uint offset, ReadOnlySpan<T> values) where T : unmanaged
    {
        Box box = new() { Left = offset, Right = offset + (uint)(values.Length * sizeof(T)), Bottom = 1, Back = 1 };
        fixed (T* data = values)
        {
            ((delegate* unmanaged[Stdcall]<nint, nint, uint, Box*, void*, uint, uint, void>)Method(48))(Pointer, buffer.Pointer, 0, &box, data, 0, 0);
        }
    }

    public void ClearRenderTargetView(ID3D11RenderTargetView? view, ReadOnlySpan<float> color)
    {
        if (color.Length < 4)
        {
            throw new ArgumentException("r, g, b and a", nameof(color));
        }
        fixed (float* values = color)
        {
            ((delegate* unmanaged[Stdcall]<nint, nint, float*, void>)Method(50))(Pointer, view?.Pointer ?? 0, values);
        }
    }

    public void ClearDepthStencilView(ID3D11DepthStencilView? view, uint flags, float depth, byte stencil) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, uint, float, byte, void>)Method(53))(Pointer, view?.Pointer ?? 0, flags, depth, stencil);

    public void ClearState() =>
        ((delegate* unmanaged[Stdcall]<nint, void>)Method(110))(Pointer);

    public void Flush() =>
        ((delegate* unmanaged[Stdcall]<nint, void>)Method(111))(Pointer);
}
