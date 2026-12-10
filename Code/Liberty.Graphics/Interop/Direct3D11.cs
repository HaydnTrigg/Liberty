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

    [LibraryImport("d3d11.dll")]
    public static partial int D3D11CreateDevice(void* adapter, int driverType, nint software, uint flags, int* featureLevels,
        uint featureLevelCount, uint sdkVersion, ID3D11Device** device, int* featureLevel, ID3D11DeviceContext** context);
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
    None = 0,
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
    Write = 2,
    ReadWrite = 3,
    WriteDiscard = 4,
    WriteNoOverwrite = 5,
}

public enum PrimitiveTopology : uint
{
    Undefined = 0,
    PointList = 1,
    LineList = 2,
    LineStrip = 3,
    TriangleList = 4,
    TriangleStrip = 5,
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
public unsafe struct SubresourceData
{
    public void* SystemMemory;
    public uint SystemMemoryPitch;
    public uint SystemMemorySlicePitch;
}

[StructLayout(LayoutKind.Sequential)]
public unsafe struct MappedSubresource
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
    private uint unused0;
    private uint unused1;

    public const uint Texture2D = 4;

    public const uint TextureCube = 9;
}

[StructLayout(LayoutKind.Sequential)]
public unsafe struct InputElementDescription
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

public unsafe struct ID3D11Device : IComInterface
{
    public static Guid Iid { get; } = new("db6f6ddb-ac77-4e88-8253-819df9bbf140");

    private readonly void** vtable;

    private void* Self => Unsafe.AsPointer(ref this);

    public int CreateBuffer(BufferDescription* description, SubresourceData* data, ID3D11Buffer** buffer) =>
        ((delegate* unmanaged[Stdcall]<void*, BufferDescription*, SubresourceData*, ID3D11Buffer**, int>)vtable[3])(Self, description, data, buffer);

    public int CreateTexture2D(Texture2DDescription* description, SubresourceData* data, ID3D11Texture2D** texture) =>
        ((delegate* unmanaged[Stdcall]<void*, Texture2DDescription*, SubresourceData*, ID3D11Texture2D**, int>)vtable[5])(Self, description, data, texture);

    public int CreateShaderResourceView(void* resource, ShaderResourceViewDescription* description, ID3D11ShaderResourceView** view) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, ShaderResourceViewDescription*, ID3D11ShaderResourceView**, int>)vtable[7])(Self, resource, description, view);

    public int CreateRenderTargetView(void* resource, void* description, ID3D11RenderTargetView** view) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, void*, ID3D11RenderTargetView**, int>)vtable[9])(Self, resource, description, view);

    public int CreateDepthStencilView(void* resource, void* description, ID3D11DepthStencilView** view) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, void*, ID3D11DepthStencilView**, int>)vtable[10])(Self, resource, description, view);

    public int CreateInputLayout(InputElementDescription* elements, uint count, void* shaderBytecode, nuint bytecodeLength, ID3D11InputLayout** layout) =>
        ((delegate* unmanaged[Stdcall]<void*, InputElementDescription*, uint, void*, nuint, ID3D11InputLayout**, int>)vtable[11])(Self, elements, count, shaderBytecode, bytecodeLength, layout);

    public int CreateVertexShader(void* bytecode, nuint length, void* linkage, ID3D11VertexShader** shader) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, nuint, void*, ID3D11VertexShader**, int>)vtable[12])(Self, bytecode, length, linkage, shader);

    public int CreatePixelShader(void* bytecode, nuint length, void* linkage, ID3D11PixelShader** shader) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, nuint, void*, ID3D11PixelShader**, int>)vtable[15])(Self, bytecode, length, linkage, shader);

    public int CreateBlendState(BlendDescription* description, ID3D11BlendState** state) =>
        ((delegate* unmanaged[Stdcall]<void*, BlendDescription*, ID3D11BlendState**, int>)vtable[20])(Self, description, state);

    public int CreateDepthStencilState(DepthStencilDescription* description, ID3D11DepthStencilState** state) =>
        ((delegate* unmanaged[Stdcall]<void*, DepthStencilDescription*, ID3D11DepthStencilState**, int>)vtable[21])(Self, description, state);

    public int CreateRasterizerState(RasterizerDescription* description, ID3D11RasterizerState** state) =>
        ((delegate* unmanaged[Stdcall]<void*, RasterizerDescription*, ID3D11RasterizerState**, int>)vtable[22])(Self, description, state);

    public int CreateSamplerState(SamplerDescription* description, ID3D11SamplerState** state) =>
        ((delegate* unmanaged[Stdcall]<void*, SamplerDescription*, ID3D11SamplerState**, int>)vtable[23])(Self, description, state);

    public int CheckFormatSupport(DxgiFormat format, uint* support) =>
        ((delegate* unmanaged[Stdcall]<void*, DxgiFormat, uint*, int>)vtable[29])(Self, format, support);

    public int GetFeatureLevel() =>
        ((delegate* unmanaged[Stdcall]<void*, int>)vtable[37])(Self);

    public int GetDeviceRemovedReason() =>
        ((delegate* unmanaged[Stdcall]<void*, int>)vtable[39])(Self);

    public const uint FormatSupportTexture2D = 0x20;

    public const uint FormatSupportShaderSample = 0x200;
}

public unsafe struct ID3D11DeviceContext : IComInterface
{
    public static Guid Iid { get; } = new("c0bfa96c-e089-44fb-8eaf-26f8796190da");

    private readonly void** vtable;

    private void* Self => Unsafe.AsPointer(ref this);

    public void VSSetConstantBuffers(uint start, uint count, ID3D11Buffer** buffers) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, uint, ID3D11Buffer**, void>)vtable[7])(Self, start, count, buffers);

    public void PSSetShaderResources(uint start, uint count, ID3D11ShaderResourceView** views) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, uint, ID3D11ShaderResourceView**, void>)vtable[8])(Self, start, count, views);

    public void PSSetShader(ID3D11PixelShader* shader, void* classInstances, uint count) =>
        ((delegate* unmanaged[Stdcall]<void*, ID3D11PixelShader*, void*, uint, void>)vtable[9])(Self, shader, classInstances, count);

    public void PSSetSamplers(uint start, uint count, ID3D11SamplerState** samplers) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, uint, ID3D11SamplerState**, void>)vtable[10])(Self, start, count, samplers);

    public void VSSetShader(ID3D11VertexShader* shader, void* classInstances, uint count) =>
        ((delegate* unmanaged[Stdcall]<void*, ID3D11VertexShader*, void*, uint, void>)vtable[11])(Self, shader, classInstances, count);

    public void DrawIndexed(uint indexCount, uint startIndex, int baseVertex) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, uint, int, void>)vtable[12])(Self, indexCount, startIndex, baseVertex);

    public void Draw(uint vertexCount, uint startVertex) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, uint, void>)vtable[13])(Self, vertexCount, startVertex);

    public int Map(void* resource, uint subresource, MapType type, uint flags, MappedSubresource* mapped) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, uint, MapType, uint, MappedSubresource*, int>)vtable[14])(Self, resource, subresource, type, flags, mapped);

    public void Unmap(void* resource, uint subresource) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, uint, void>)vtable[15])(Self, resource, subresource);

    public void PSSetConstantBuffers(uint start, uint count, ID3D11Buffer** buffers) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, uint, ID3D11Buffer**, void>)vtable[16])(Self, start, count, buffers);

    public void IASetInputLayout(ID3D11InputLayout* layout) =>
        ((delegate* unmanaged[Stdcall]<void*, ID3D11InputLayout*, void>)vtable[17])(Self, layout);

    public void IASetVertexBuffers(uint start, uint count, ID3D11Buffer** buffers, uint* strides, uint* offsets) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, uint, ID3D11Buffer**, uint*, uint*, void>)vtable[18])(Self, start, count, buffers, strides, offsets);

    public void IASetIndexBuffer(ID3D11Buffer* buffer, DxgiFormat format, uint offset) =>
        ((delegate* unmanaged[Stdcall]<void*, ID3D11Buffer*, DxgiFormat, uint, void>)vtable[19])(Self, buffer, format, offset);

    public void IASetPrimitiveTopology(PrimitiveTopology topology) =>
        ((delegate* unmanaged[Stdcall]<void*, PrimitiveTopology, void>)vtable[24])(Self, topology);

    public void VSSetShaderResources(uint start, uint count, ID3D11ShaderResourceView** views) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, uint, ID3D11ShaderResourceView**, void>)vtable[25])(Self, start, count, views);

    public void OMSetRenderTargets(uint count, ID3D11RenderTargetView** views, ID3D11DepthStencilView* depthStencil) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, ID3D11RenderTargetView**, ID3D11DepthStencilView*, void>)vtable[33])(Self, count, views, depthStencil);

    public void OMSetBlendState(ID3D11BlendState* state, float* blendFactor, uint sampleMask) =>
        ((delegate* unmanaged[Stdcall]<void*, ID3D11BlendState*, float*, uint, void>)vtable[35])(Self, state, blendFactor, sampleMask);

    public void OMSetDepthStencilState(ID3D11DepthStencilState* state, uint stencilReference) =>
        ((delegate* unmanaged[Stdcall]<void*, ID3D11DepthStencilState*, uint, void>)vtable[36])(Self, state, stencilReference);

    public void RSSetState(ID3D11RasterizerState* state) =>
        ((delegate* unmanaged[Stdcall]<void*, ID3D11RasterizerState*, void>)vtable[43])(Self, state);

    public void RSSetViewports(uint count, Viewport* viewports) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, Viewport*, void>)vtable[44])(Self, count, viewports);

    public void CopySubresourceRegion(void* destination, uint destinationSubresource, uint x, uint y, uint z, void* source, uint sourceSubresource, Box* box) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, uint, uint, uint, uint, void*, uint, Box*, void>)vtable[46])(Self, destination, destinationSubresource, x, y, z, source, sourceSubresource, box);

    public void CopyResource(void* destination, void* source) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, void*, void>)vtable[47])(Self, destination, source);

    public void UpdateSubresource(void* resource, uint subresource, Box* box, void* data, uint rowPitch, uint depthPitch) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, uint, Box*, void*, uint, uint, void>)vtable[48])(Self, resource, subresource, box, data, rowPitch, depthPitch);

    public void ClearRenderTargetView(ID3D11RenderTargetView* view, float* color) =>
        ((delegate* unmanaged[Stdcall]<void*, ID3D11RenderTargetView*, float*, void>)vtable[50])(Self, view, color);

    public void ClearDepthStencilView(ID3D11DepthStencilView* view, uint flags, float depth, byte stencil) =>
        ((delegate* unmanaged[Stdcall]<void*, ID3D11DepthStencilView*, uint, float, byte, void>)vtable[53])(Self, view, flags, depth, stencil);

    public void ClearState() =>
        ((delegate* unmanaged[Stdcall]<void*, void>)vtable[110])(Self);

    public void Flush() =>
        ((delegate* unmanaged[Stdcall]<void*, void>)vtable[111])(Self);

    public const uint ClearDepth = 0x1;

    public const uint ClearStencil = 0x2;
}

public unsafe struct ID3D11Texture2D : IComInterface
{
    public static Guid Iid { get; } = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    private readonly void** vtable;

    private void* Self => Unsafe.AsPointer(ref this);

    public void GetDesc(Texture2DDescription* description) =>
        ((delegate* unmanaged[Stdcall]<void*, Texture2DDescription*, void>)vtable[10])(Self, description);
}

public struct ID3D11Buffer : IComInterface
{
    public static Guid Iid { get; } = new("48570b85-d1ee-4fcd-a250-eb350722b037");
}

public struct ID3D11ShaderResourceView : IComInterface
{
    public static Guid Iid { get; } = new("b0e06fe0-8192-4e1a-b1ca-36d7414710b2");
}

public struct ID3D11RenderTargetView : IComInterface
{
    public static Guid Iid { get; } = new("dfdba067-0b8d-4865-875b-d7b4516cc164");
}

public struct ID3D11DepthStencilView : IComInterface
{
    public static Guid Iid { get; } = new("9fdac92a-1876-48c3-afad-25b94f84a9b6");
}

public struct ID3D11InputLayout : IComInterface
{
    public static Guid Iid { get; } = new("e4819ddc-4cf0-4025-bd26-5de82a3e07b7");
}

public struct ID3D11VertexShader : IComInterface
{
    public static Guid Iid { get; } = new("3b301d64-d678-4289-8897-22f8928b72f3");
}

public struct ID3D11PixelShader : IComInterface
{
    public static Guid Iid { get; } = new("ea82e40d-51dc-4f33-93d4-db7c9125ae8c");
}

public struct ID3D11BlendState : IComInterface
{
    public static Guid Iid { get; } = new("75b68faa-347d-4159-8f45-a0640f01cd9a");
}

public struct ID3D11DepthStencilState : IComInterface
{
    public static Guid Iid { get; } = new("03823efb-8d8f-4e1c-9aa2-f64bb2cbfdf1");
}

public struct ID3D11RasterizerState : IComInterface
{
    public static Guid Iid { get; } = new("9bb4ab81-ab1a-4d8f-b506-fc04200b6ee7");
}

public struct ID3D11SamplerState : IComInterface
{
    public static Guid Iid { get; } = new("da6fea51-564c-4487-9810-f0d0f9b4e3a5");
}
