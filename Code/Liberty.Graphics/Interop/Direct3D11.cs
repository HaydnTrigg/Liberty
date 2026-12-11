using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public static unsafe partial class Direct3D11
{
    public const uint SdkVersion = 7;

    public const int DriverTypeHardware = 1;

    public const int DriverTypeWarp = 5;

    public const uint CreateDeviceBgraSupport = 0x20;

    public const uint CreateDeviceDebug = 0x2;

    public const int FeatureLevel10_0 = 0xA000;

    public const int FeatureLevel10_1 = 0xA100;

    public const int FeatureLevel11_0 = 0xB000;

    public static int CreateDevice(int driverType, uint flags, ReadOnlySpan<int> featureLevels, out ID3D11Device? device, out int featureLevel,
        out ID3D11DeviceContext? context)
    {
        nint createdDevice = 0;
        nint createdContext = 0;
        int level = 0;
        int result;
        fixed (int* levels = featureLevels)
        {
            result = D3D11CreateDevice(null, driverType, 0, flags, levels, (uint)featureLevels.Length, SdkVersion, &createdDevice, &level,
                &createdContext);
        }
        device = Com.Wrap<ID3D11Device>(createdDevice);
        context = Com.Wrap<ID3D11DeviceContext>(createdContext);
        featureLevel = level;
        return result;
    }

    [LibraryImport("d3d11.dll")]
    private static partial int D3D11CreateDevice(void* adapter, int driverType, nint software, uint flags, int* featureLevels,
        uint featureLevelCount, uint sdkVersion, nint* device, int* featureLevel, nint* context);

    internal static void Pointers<T>(ReadOnlySpan<T?> objects, Span<nint> pointers) where T : ComObject
    {
        for (int index = 0; index < objects.Length; index++)
        {
            pointers[index] = objects[index]?.Pointer ?? 0;
        }
    }
}

public enum Usage : uint
{
    Default = 0,
    Immutable = 1,
    Dynamic = 2,
    Staging = 3,
}

[Flags]
public enum BindFlags : uint
{
    VertexBuffer = 0x1,
    IndexBuffer = 0x2,
    ConstantBuffer = 0x4,
    ShaderResource = 0x8,
    RenderTarget = 0x20,
    DepthStencil = 0x40,
}

[Flags]
public enum CpuAccessFlags : uint
{
    None = 0,
    Write = 0x10000,
    Read = 0x20000,
}

public enum MapType : uint
{
    Read = 1,
    WriteDiscard = 4,
    WriteNoOverwrite = 5,
}

public enum PrimitiveTopology : uint
{
    TriangleList = 4,
}

[StructLayout(LayoutKind.Sequential)]
public struct BufferDescription
{
    public uint ByteWidth;
    public Usage Usage;
    public BindFlags BindFlags;
    public CpuAccessFlags CpuAccessFlags;
    public uint MiscFlags;
    public uint StructureByteStride;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct SubresourceData
{
    public void* SystemMemory;
    public uint SystemMemoryPitch;
    public uint SystemMemorySlicePitch;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct MappedSubresource
{
    public void* Data;
    public uint RowPitch;
    public uint DepthPitch;
}

[StructLayout(LayoutKind.Sequential)]
public struct SampleDescription
{
    public uint Count;
    public uint Quality;
}

[StructLayout(LayoutKind.Sequential)]
public struct Texture2DDescription
{
    public uint Width;
    public uint Height;
    public uint MipLevels;
    public uint ArraySize;
    public DxgiFormat Format;
    public SampleDescription SampleDesc;
    public Usage Usage;
    public BindFlags BindFlags;
    public CpuAccessFlags CpuAccessFlags;
    public uint MiscFlags;

    public const uint MiscTextureCube = 0x4;
}

[StructLayout(LayoutKind.Sequential)]
public struct ShaderResourceViewDescription
{
    public DxgiFormat Format;
    public uint ViewDimension;
    public uint MostDetailedMip;
    public uint MipLevels;
    private uint FirstArraySlice;
    private uint ArraySize;

    public const uint Texture2D = 4;

    public const uint TextureCube = 9;
}

public readonly record struct InputElement(string SemanticName, uint SemanticIndex, DxgiFormat Format, uint InputSlot, uint AlignedByteOffset);

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct InputElementDescription
{
    public byte* SemanticName;
    public uint SemanticIndex;
    public DxgiFormat Format;
    public uint InputSlot;
    public uint AlignedByteOffset;
    public uint InputSlotClass;
    public uint InstanceDataStepRate;
}

[StructLayout(LayoutKind.Sequential)]
public struct RenderTargetBlendDescription
{
    public int BlendEnable;
    public uint SourceBlend;
    public uint DestinationBlend;
    public uint BlendOperation;
    public uint SourceBlendAlpha;
    public uint DestinationBlendAlpha;
    public uint BlendOperationAlpha;
    public byte RenderTargetWriteMask;
}

[StructLayout(LayoutKind.Sequential)]
public struct BlendDescription
{
    public int AlphaToCoverageEnable;
    public int IndependentBlendEnable;
    public RenderTargetBlendArray RenderTarget;
}

[InlineArray(8)]
public struct RenderTargetBlendArray
{
    private RenderTargetBlendDescription element;
}

[StructLayout(LayoutKind.Sequential)]
public struct DepthStencilOperationDescription
{
    public uint StencilFailOperation;
    public uint StencilDepthFailOperation;
    public uint StencilPassOperation;
    public uint StencilFunction;
}

[StructLayout(LayoutKind.Sequential)]
public struct DepthStencilDescription
{
    public int DepthEnable;
    public uint DepthWriteMask;
    public uint DepthFunction;
    public int StencilEnable;
    public byte StencilReadMask;
    public byte StencilWriteMask;
    public DepthStencilOperationDescription FrontFace;
    public DepthStencilOperationDescription BackFace;
}

[StructLayout(LayoutKind.Sequential)]
public struct RasterizerDescription
{
    public uint FillMode;
    public uint CullMode;
    public int FrontCounterClockwise;
    public int DepthBias;
    public float DepthBiasClamp;
    public float SlopeScaledDepthBias;
    public int DepthClipEnable;
    public int ScissorEnable;
    public int MultisampleEnable;
    public int AntialiasedLineEnable;
}

[StructLayout(LayoutKind.Sequential)]
public struct SamplerDescription
{
    public uint Filter;
    public uint AddressU;
    public uint AddressV;
    public uint AddressW;
    public float MipLodBias;
    public uint MaxAnisotropy;
    public uint ComparisonFunction;
    public float BorderRed;
    public float BorderGreen;
    public float BorderBlue;
    public float BorderAlpha;
    public float MinLod;
    public float MaxLod;
}

[StructLayout(LayoutKind.Sequential)]
public struct Viewport
{
    public float TopLeftX;
    public float TopLeftY;
    public float Width;
    public float Height;
    public float MinDepth;
    public float MaxDepth;
}

[StructLayout(LayoutKind.Sequential)]
public struct Box
{
    public uint Left;
    public uint Top;
    public uint Front;
    public uint Right;
    public uint Bottom;
    public uint Back;
}

public sealed unsafe class ID3D11Device(nint pointer) : ComObject(pointer), IComObject<ID3D11Device>
{
    public static Guid Iid { get; } = new("db6f6ddb-ac77-4e88-8253-819df9bbf140");

    public static ID3D11Device Wrap(nint pointer) => new(pointer);

    public const uint FormatSupportTexture2D = 0x20;

    public const uint FormatSupportShaderSample = 0x200;

    private static int Created<T>(int result, nint created, out T? made) where T : ComObject, IComObject<T>
    {
        made = Com.Wrap<T>(created);
        return result;
    }

    public int CreateBuffer(in BufferDescription description, out ID3D11Buffer? buffer)
    {
        nint created = 0;
        int result;
        fixed (BufferDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, BufferDescription*, SubresourceData*, nint*, int>)Method(3))(Pointer, values, null, &created);
        }
        return Created(result, created, out buffer);
    }

    public int CreateBuffer<T>(in BufferDescription description, ReadOnlySpan<T> contents, out ID3D11Buffer? buffer) where T : unmanaged
    {
        if ((ulong)contents.Length * (ulong)sizeof(T) < description.ByteWidth)
        {
            throw new ArgumentException("the buffer's bytes", nameof(contents));
        }
        nint created = 0;
        int result;
        fixed (BufferDescription* values = &description)
        fixed (T* data = contents)
        {
            SubresourceData initial = new() { SystemMemory = data };
            result = ((delegate* unmanaged[Stdcall]<nint, BufferDescription*, SubresourceData*, nint*, int>)Method(3))(Pointer, values, &initial, &created);
        }
        return Created(result, created, out buffer);
    }

    public int CreateConstantBuffer<T>(out ID3D11Buffer? buffer) where T : unmanaged =>
        CreateBuffer(new BufferDescription
        {
            ByteWidth = (uint)sizeof(T),
            Usage = Usage.Dynamic,
            BindFlags = BindFlags.ConstantBuffer,
            CpuAccessFlags = CpuAccessFlags.Write,
        }, out buffer);

    public int CreateTexture2D(in Texture2DDescription description, out ID3D11Texture2D? texture)
    {
        nint created = 0;
        int result;
        fixed (Texture2DDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, Texture2DDescription*, SubresourceData*, nint*, int>)Method(5))(Pointer, values, null, &created);
        }
        return Created(result, created, out texture);
    }

    public int CreateShaderResourceView(ComObject resource, out ID3D11ShaderResourceView? view)
    {
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, nint, ShaderResourceViewDescription*, nint*, int>)Method(7))(Pointer, resource.Pointer, null, &created);
        return Created(result, created, out view);
    }

    public int CreateShaderResourceView(ComObject resource, in ShaderResourceViewDescription description, out ID3D11ShaderResourceView? view)
    {
        nint created = 0;
        int result;
        fixed (ShaderResourceViewDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, nint, ShaderResourceViewDescription*, nint*, int>)Method(7))(Pointer, resource.Pointer, values, &created);
        }
        return Created(result, created, out view);
    }

    public int CreateRenderTargetView(ComObject resource, out ID3D11RenderTargetView? view)
    {
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, nint, void*, nint*, int>)Method(9))(Pointer, resource.Pointer, null, &created);
        return Created(result, created, out view);
    }

    public int CreateDepthStencilView(ComObject resource, out ID3D11DepthStencilView? view)
    {
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, nint, void*, nint*, int>)Method(10))(Pointer, resource.Pointer, null, &created);
        return Created(result, created, out view);
    }

    public int CreateInputLayout(ReadOnlySpan<InputElement> elements, ReadOnlySpan<byte> shaderCode, out ID3D11InputLayout? layout)
    {
        InputElementDescription[] descriptions = new InputElementDescription[elements.Length];
        nint[] names = new nint[elements.Length];
        try
        {
            for (int index = 0; index < elements.Length; index++)
            {
                InputElement element = elements[index];
                names[index] = Marshal.StringToHGlobalAnsi(element.SemanticName);
                descriptions[index] = new InputElementDescription
                {
                    SemanticName = (byte*)names[index],
                    SemanticIndex = element.SemanticIndex,
                    Format = element.Format,
                    InputSlot = element.InputSlot,
                    AlignedByteOffset = element.AlignedByteOffset,
                };
            }
            nint created = 0;
            int result;
            fixed (InputElementDescription* first = descriptions)
            fixed (byte* code = shaderCode)
            {
                result = ((delegate* unmanaged[Stdcall]<nint, InputElementDescription*, uint, void*, nuint, nint*, int>)Method(11))(
                    Pointer, first, (uint)elements.Length, code, (nuint)shaderCode.Length, &created);
            }
            return Created(result, created, out layout);
        }
        finally
        {
            foreach (nint name in names)
            {
                Marshal.FreeHGlobal(name);
            }
        }
    }

    public int CreateVertexShader(ReadOnlySpan<byte> code, out ID3D11VertexShader? shader)
    {
        nint created = 0;
        int result;
        fixed (byte* bytes = code)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, void*, nuint, void*, nint*, int>)Method(12))(Pointer, bytes, (nuint)code.Length, null, &created);
        }
        return Created(result, created, out shader);
    }

    public int CreatePixelShader(ReadOnlySpan<byte> code, out ID3D11PixelShader? shader)
    {
        nint created = 0;
        int result;
        fixed (byte* bytes = code)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, void*, nuint, void*, nint*, int>)Method(15))(Pointer, bytes, (nuint)code.Length, null, &created);
        }
        return Created(result, created, out shader);
    }

    public int CreateBlendState(in BlendDescription description, out ID3D11BlendState? state)
    {
        nint created = 0;
        int result;
        fixed (BlendDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, BlendDescription*, nint*, int>)Method(20))(Pointer, values, &created);
        }
        return Created(result, created, out state);
    }

    public int CreateDepthStencilState(in DepthStencilDescription description, out ID3D11DepthStencilState? state)
    {
        nint created = 0;
        int result;
        fixed (DepthStencilDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, DepthStencilDescription*, nint*, int>)Method(21))(Pointer, values, &created);
        }
        return Created(result, created, out state);
    }

    public int CreateRasterizerState(in RasterizerDescription description, out ID3D11RasterizerState? state)
    {
        nint created = 0;
        int result;
        fixed (RasterizerDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, RasterizerDescription*, nint*, int>)Method(22))(Pointer, values, &created);
        }
        return Created(result, created, out state);
    }

    public int CreateSamplerState(in SamplerDescription description, out ID3D11SamplerState? state)
    {
        nint created = 0;
        int result;
        fixed (SamplerDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, SamplerDescription*, nint*, int>)Method(23))(Pointer, values, &created);
        }
        return Created(result, created, out state);
    }

    public int CheckFormatSupport(DxgiFormat format, out uint support)
    {
        uint value = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, DxgiFormat, uint*, int>)Method(29))(Pointer, format, &value);
        support = value;
        return result;
    }

    public int GetDeviceRemovedReason() =>
        ((delegate* unmanaged[Stdcall]<nint, int>)Method(39))(Pointer);
}

public sealed unsafe class ID3D11DeviceContext(nint pointer) : ComObject(pointer), IComObject<ID3D11DeviceContext>
{
    public static Guid Iid { get; } = new("c0bfa96c-e089-44fb-8eaf-26f8796190da");

    public static ID3D11DeviceContext Wrap(nint pointer) => new(pointer);

    public const uint ClearDepth = 0x1;

    public const uint ClearStencil = 0x2;

    private const int MaxObjects = 16;

    private void SetObjects<T>(int slot, uint start, ReadOnlySpan<T?> objects) where T : ComObject
    {
        if (objects.Length > MaxObjects)
        {
            throw new ArgumentException($"at most {MaxObjects} objects", nameof(objects));
        }
        nint* pointers = stackalloc nint[MaxObjects];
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
        if (views.Length > 8)
        {
            throw new ArgumentException("at most 8 render targets", nameof(views));
        }
        nint* pointers = stackalloc nint[8];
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

public sealed class ID3D11Texture2D(nint pointer) : ComObject(pointer), IComObject<ID3D11Texture2D>
{
    public static Guid Iid { get; } = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    public static ID3D11Texture2D Wrap(nint pointer) => new(pointer);
}

public sealed class ID3D11Buffer(nint pointer) : ComObject(pointer), IComObject<ID3D11Buffer>
{
    public static Guid Iid { get; } = new("48570b85-d1ee-4fcd-a250-eb350722b037");

    public static ID3D11Buffer Wrap(nint pointer) => new(pointer);
}

public sealed class ID3D11ShaderResourceView(nint pointer) : ComObject(pointer), IComObject<ID3D11ShaderResourceView>
{
    public static Guid Iid { get; } = new("b0e06fe0-8192-4e1a-b1ca-36d7414710b2");

    public static ID3D11ShaderResourceView Wrap(nint pointer) => new(pointer);
}

public sealed class ID3D11RenderTargetView(nint pointer) : ComObject(pointer), IComObject<ID3D11RenderTargetView>
{
    public static Guid Iid { get; } = new("dfdba067-0b8d-4865-875b-d7b4516cc164");

    public static ID3D11RenderTargetView Wrap(nint pointer) => new(pointer);
}

public sealed class ID3D11DepthStencilView(nint pointer) : ComObject(pointer), IComObject<ID3D11DepthStencilView>
{
    public static Guid Iid { get; } = new("9fdac92a-1876-48c3-afad-25b94f84a9b6");

    public static ID3D11DepthStencilView Wrap(nint pointer) => new(pointer);
}

public sealed class ID3D11InputLayout(nint pointer) : ComObject(pointer), IComObject<ID3D11InputLayout>
{
    public static Guid Iid { get; } = new("e4819ddc-4cf0-4025-bd26-5de82a3e07b7");

    public static ID3D11InputLayout Wrap(nint pointer) => new(pointer);
}

public sealed class ID3D11VertexShader(nint pointer) : ComObject(pointer), IComObject<ID3D11VertexShader>
{
    public static Guid Iid { get; } = new("3b301d64-d678-4289-8897-22f8928b72f3");

    public static ID3D11VertexShader Wrap(nint pointer) => new(pointer);
}

public sealed class ID3D11PixelShader(nint pointer) : ComObject(pointer), IComObject<ID3D11PixelShader>
{
    public static Guid Iid { get; } = new("ea82e40d-51dc-4f33-93d4-db7c9125ae8c");

    public static ID3D11PixelShader Wrap(nint pointer) => new(pointer);
}

public sealed class ID3D11BlendState(nint pointer) : ComObject(pointer), IComObject<ID3D11BlendState>
{
    public static Guid Iid { get; } = new("75b68faa-347d-4159-8f45-a0640f01cd9a");

    public static ID3D11BlendState Wrap(nint pointer) => new(pointer);
}

public sealed class ID3D11DepthStencilState(nint pointer) : ComObject(pointer), IComObject<ID3D11DepthStencilState>
{
    public static Guid Iid { get; } = new("03823efb-8d8f-4e1c-9aa2-f64bb2cbfdf1");

    public static ID3D11DepthStencilState Wrap(nint pointer) => new(pointer);
}

public sealed class ID3D11RasterizerState(nint pointer) : ComObject(pointer), IComObject<ID3D11RasterizerState>
{
    public static Guid Iid { get; } = new("9bb4ab81-ab1a-4d8f-b506-fc04200b6ee7");

    public static ID3D11RasterizerState Wrap(nint pointer) => new(pointer);
}

public sealed class ID3D11SamplerState(nint pointer) : ComObject(pointer), IComObject<ID3D11SamplerState>
{
    public static Guid Iid { get; } = new("da6fea51-564c-4487-9810-f0d0f9b4e3a5");

    public static ID3D11SamplerState Wrap(nint pointer) => new(pointer);
}
