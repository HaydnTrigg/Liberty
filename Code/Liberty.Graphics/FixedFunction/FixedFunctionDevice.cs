using System;
using System.Collections.Generic;
using Liberty.Graphics.Interop;
using Liberty.Graphics.Shaders;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.FixedFunction;

internal readonly record struct BlendKey(bool Enable, uint Source, uint Destination, uint Operation, uint WriteMask);

internal readonly record struct DepthStencilKey(bool DepthEnable, bool DepthWrite, uint DepthFunction, bool StencilEnable, uint Fail, uint DepthFail,
    uint Pass, uint Function, byte ReadMask, byte WriteMask);

internal readonly record struct RasterizerKey(uint FillMode, uint CullMode, int DepthBias);

internal readonly record struct SamplerKey(uint MinFilter, uint MagFilter, uint MipFilter, uint AddressU, uint AddressV, uint AddressW,
    uint BorderColor, uint MaxMipLevel, uint LodBias, uint MaxAnisotropy);

internal sealed unsafe class FixedFunctionDevice : IDisposable
{
    private const uint DefaultWeights = 0;
    private const uint DefaultIndices = 16;
    private const uint DefaultNormal = 20;
    private const uint DefaultDiffuse = 32;
    private const uint DefaultSpecular = 36;
    private const uint DefaultTexture = 40;
    private const uint DefaultsSize = 56;

    private const uint VertexRingSize = 4 << 20;
    private const uint IndexRingSize = 1 << 20;

    private readonly GraphicsDevice device;
    private readonly byte[] vertexCode;
    private ComPtr<ID3D11VertexShader> vertexShader;
    private ComPtr<ID3D11PixelShader> pixelShader;
    private ComPtr<ID3D11Buffer> defaults;
    private readonly ComPtr<ID3D11Buffer>[] constants = new ComPtr<ID3D11Buffer>[4];
    private readonly Dictionary<uint, ComPtr<ID3D11InputLayout>> layouts = [];
    private readonly Dictionary<BlendKey, ComPtr<ID3D11BlendState>> blendStates = [];
    private readonly Dictionary<DepthStencilKey, ComPtr<ID3D11DepthStencilState>> depthStencilStates = [];
    private readonly Dictionary<RasterizerKey, ComPtr<ID3D11RasterizerState>> rasterizerStates = [];
    private readonly Dictionary<SamplerKey, ComPtr<ID3D11SamplerState>> samplers = [];
    private ComPtr<ID3D11Buffer> vertexRing;
    private uint vertexRingUsed;
    private uint vertexRingSize;
    private ComPtr<ID3D11Buffer> indexRing;
    private uint indexRingUsed;
    private uint indexRingSize;

    public FixedFunctionDevice(GraphicsDevice device)
    {
        this.device = device;
        vertexCode = ShaderCode.Load("FixedFunction", "VertexMain");
        byte[] pixelCode = ShaderCode.Load("FixedFunction", "PixelMain");
        ID3D11VertexShader* createdVertex = null;
        ID3D11PixelShader* createdPixel = null;
        fixed (byte* code = vertexCode)
        {
            HResult.Check(device.Device->CreateVertexShader(code, (nuint)vertexCode.Length, null, &createdVertex), "CreateVertexShader(FixedFunction)");
        }
        fixed (byte* code = pixelCode)
        {
            HResult.Check(device.Device->CreatePixelShader(code, (nuint)pixelCode.Length, null, &createdPixel), "CreatePixelShader(FixedFunction)");
        }
        vertexShader = new(createdVertex);
        pixelShader = new(createdPixel);

        byte* values = stackalloc byte[(int)DefaultsSize];
        new Span<byte>(values, (int)DefaultsSize).Clear();
        *(uint*)(values + DefaultDiffuse) = 0xFFFFFFFF;
        BufferDescription defaultsDescription = new() { ByteWidth = DefaultsSize, Usage = Usage.Immutable, BindFlags = BindFlags.VertexBuffer };
        SubresourceData data = new() { SystemMemory = values };
        ID3D11Buffer* createdDefaults = null;
        HResult.Check(device.Device->CreateBuffer(&defaultsDescription, &data, &createdDefaults), "CreateBuffer(vertex defaults)");
        defaults = new(createdDefaults);

        uint[] sizes = [(uint)sizeof(TransformConstants), (uint)sizeof(LightingConstants), (uint)sizeof(PixelConstants), (uint)sizeof(DrawConstants)];
        for (int index = 0; index < sizes.Length; index++)
        {
            BufferDescription description = new()
            {
                ByteWidth = sizes[index],
                Usage = Usage.Dynamic,
                BindFlags = BindFlags.ConstantBuffer,
                CpuAccessFlags = CpuAccessFlags.Write,
            };
            ID3D11Buffer* created = null;
            HResult.Check(device.Device->CreateBuffer(&description, null, &created), "CreateBuffer(fixed function constants)");
            constants[index] = new(created);
        }
    }

    public bool IsValid => !vertexShader.IsNull && !pixelShader.IsNull && !defaults.IsNull && !constants[3].IsNull;

    public void Bind()
    {
        ID3D11DeviceContext* context = device.Context;
        context->VSSetShader(vertexShader.Pointer, null, 0);
        context->PSSetShader(pixelShader.Pointer, null, 0);
        ID3D11Buffer** buffers = stackalloc ID3D11Buffer*[4] { constants[0].Pointer, constants[1].Pointer, constants[2].Pointer, constants[3].Pointer };
        context->VSSetConstantBuffers(0, 4, buffers);
        context->PSSetConstantBuffers(0, 4, buffers);
        ID3D11Buffer* defaultsBuffer = defaults.Pointer;
        uint stride = 0;
        uint offset = 0;
        context->IASetVertexBuffers(1, 1, &defaultsBuffer, &stride, &offset);
    }

    public void WriteConstants(int index, void* data, uint size)
    {
        MappedSubresource mapped;
        if (HResult.Check(device.Context->Map(constants[index].Pointer, 0, MapType.WriteDiscard, 0, &mapped), "Map(constants)"))
        {
            Buffer.MemoryCopy(data, mapped.Data, size, size);
            device.Context->Unmap(constants[index].Pointer, 0);
        }
    }

    public ID3D11InputLayout* Layout(uint format)
    {
        if (layouts.TryGetValue(format, out ComPtr<ID3D11InputLayout> layout))
        {
            return layout.Pointer;
        }

        InputElementDescription* elements = stackalloc InputElementDescription[14];
        int count = 0;
        fixed (byte* position = "POSITION"u8, weights = "BLENDWEIGHT"u8, indices = "BLENDINDICES"u8, normal = "NORMAL"u8, color = "COLOR"u8, texture = "TEXCOORD"u8)
        {
            bool rhw = (format & 0xE) == VertexFormat.XyzRhw;
            Add(elements, ref count, position, 0, rhw ? DxgiFormat.R32G32B32A32Float : DxgiFormat.R32G32B32Float, true, 0);

            int betas = VertexFormat.BlendValues(format);
            bool byteIndices = (format & VertexFormat.LastBetaUByte4) != 0 && betas > 0;
            int weightCount = byteIndices ? betas - 1 : betas;
            if (weightCount > 4)
            {
                Log.Once(LogSeverity.Warning, "Fixed function 5 weights", "Liberty.Graphics: a vertex format with five blend weights (the fifth is not used)");
            }
            Add(elements, ref count, weights, 0, weightCount > 0 ? FloatFormat(Math.Min(4, weightCount)) : DxgiFormat.R32G32B32A32Float, weightCount > 0,
                weightCount > 0 ? 12 : DefaultWeights);
            Add(elements, ref count, indices, 0, DxgiFormat.R8G8B8A8Uint, byteIndices, byteIndices ? 12 + (uint)weightCount * 4 : DefaultIndices);

            uint offset = (uint)VertexFormat.PositionSize(format);
            bool hasNormal = (format & VertexFormat.Normal) != 0;
            Add(elements, ref count, normal, 0, DxgiFormat.R32G32B32Float, hasNormal, hasNormal ? offset : DefaultNormal);
            offset += hasNormal ? 12u : 0;
            offset += (format & VertexFormat.PointSize) != 0 ? 4u : 0;
            bool hasDiffuse = (format & VertexFormat.Diffuse) != 0;
            Add(elements, ref count, color, 0, DxgiFormat.R8G8B8A8Unorm, hasDiffuse, hasDiffuse ? offset : DefaultDiffuse);
            offset += hasDiffuse ? 4u : 0;
            bool hasSpecular = (format & VertexFormat.Specular) != 0;
            Add(elements, ref count, color, 1, DxgiFormat.R8G8B8A8Unorm, hasSpecular, hasSpecular ? offset : DefaultSpecular);
            offset += hasSpecular ? 4u : 0;

            int sets = VertexFormat.TextureSets(format);
            for (int set = 0; set < FixedFunctionConstants.Stages; set++)
            {
                if (set < sets)
                {
                    int size = VertexFormat.TextureSetSize(format, set);
                    Add(elements, ref count, texture, (uint)set, FloatFormat(size), true, offset);
                    offset += (uint)size * 4;
                }
                else
                {
                    Add(elements, ref count, texture, (uint)set, DxgiFormat.R32G32B32A32Float, false, DefaultTexture);
                }
            }

            ID3D11InputLayout* created = null;
            fixed (byte* code = vertexCode)
            {
                HResult.Check(device.Device->CreateInputLayout(elements, (uint)count, code, (nuint)vertexCode.Length, &created),
                    $"CreateInputLayout(FVF 0x{format:X})");
            }
            layouts[format] = new ComPtr<ID3D11InputLayout>(created);
            return created;
        }
    }

    private static void Add(InputElementDescription* elements, ref int count, byte* name, uint index, DxgiFormat format, bool fromVertex, uint offset) =>
        elements[count++] = new InputElementDescription
        {
            SemanticName = name,
            SemanticIndex = index,
            Format = format,
            InputSlot = fromVertex ? 0u : 1u,
            AlignedByteOffset = offset,
        };

    private static DxgiFormat FloatFormat(int count) => count switch
    {
        1 => DxgiFormat.R32Float,
        2 => DxgiFormat.R32G32Float,
        3 => DxgiFormat.R32G32B32Float,
        _ => DxgiFormat.R32G32B32A32Float,
    };

    public ID3D11BlendState* Blend(BlendKey key)
    {
        if (blendStates.TryGetValue(key, out ComPtr<ID3D11BlendState> state))
        {
            return state.Pointer;
        }
        (uint source, uint destination) = (BlendFactor(key.Source, true), BlendFactor(key.Destination, false));
        if (key.Source == 12)
        {
            (source, destination) = (5, 6);
        }
        else if (key.Source == 13)
        {
            (source, destination) = (6, 5);
        }
        BlendDescription description = new();
        description.RenderTarget[0] = new RenderTargetBlendDescription
        {
            BlendEnable = key.Enable ? 1 : 0,
            SourceBlend = source,
            DestinationBlend = destination,
            BlendOperation = key.Operation is >= 1 and <= 5 ? key.Operation : 1,
            SourceBlendAlpha = 2,
            DestinationBlendAlpha = 1,
            BlendOperationAlpha = 1,
            RenderTargetWriteMask = (byte)(key.WriteMask & 0xF),
        };
        ID3D11BlendState* created = null;
        HResult.Check(device.Device->CreateBlendState(&description, &created), "CreateBlendState");
        blendStates[key] = new(created);
        return created;
    }

    private static uint BlendFactor(uint factor, bool source) => factor switch
    {
        >= 1 and <= 6 or 9 or 10 or 11 => factor,
        7 => 2,
        8 => 1,
        _ => source ? 2u : 1u,
    };

    public ID3D11DepthStencilState* DepthStencil(DepthStencilKey key)
    {
        if (depthStencilStates.TryGetValue(key, out ComPtr<ID3D11DepthStencilState> state))
        {
            return state.Pointer;
        }
        DepthStencilOperationDescription face = new()
        {
            StencilFailOperation = Clamp(key.Fail, 1, 8),
            StencilDepthFailOperation = Clamp(key.DepthFail, 1, 8),
            StencilPassOperation = Clamp(key.Pass, 1, 8),
            StencilFunction = Clamp(key.Function, 1, 8),
        };
        DepthStencilDescription description = new()
        {
            DepthEnable = key.DepthEnable ? 1 : 0,
            DepthWriteMask = key.DepthWrite ? 1u : 0u,
            DepthFunction = Clamp(key.DepthFunction, 1, 8),
            StencilEnable = key.StencilEnable ? 1 : 0,
            StencilReadMask = key.ReadMask,
            StencilWriteMask = key.WriteMask,
            FrontFace = face,
            BackFace = face,
        };
        ID3D11DepthStencilState* created = null;
        HResult.Check(device.Device->CreateDepthStencilState(&description, &created), "CreateDepthStencilState");
        depthStencilStates[key] = new(created);
        return created;
    }

    public ID3D11RasterizerState* Rasterizer(RasterizerKey key)
    {
        if (rasterizerStates.TryGetValue(key, out ComPtr<ID3D11RasterizerState> state))
        {
            return state.Pointer;
        }
        RasterizerDescription description = new()
        {
            FillMode = key.FillMode == 2 ? 2u : 3u,
            CullMode = Clamp(key.CullMode, 1, 3),
            DepthBias = key.DepthBias,
            DepthClipEnable = 1,
        };
        ID3D11RasterizerState* created = null;
        HResult.Check(device.Device->CreateRasterizerState(&description, &created), "CreateRasterizerState");
        rasterizerStates[key] = new(created);
        return created;
    }

    public ID3D11SamplerState* Sampler(SamplerKey key)
    {
        if (samplers.TryGetValue(key, out ComPtr<ID3D11SamplerState> state))
        {
            return state.Pointer;
        }
        bool anisotropic = key.MinFilter == 3 || key.MagFilter == 3;
        uint filter = anisotropic ? 0x55u :
            (key.MinFilter == 2 ? 0x10u : 0) | (key.MagFilter == 2 ? 0x4u : 0) | (key.MipFilter >= 2 ? 0x1u : 0);
        float* border = stackalloc float[4];
        GraphicsDevice.ColorToFloats(key.BorderColor, border);
        SamplerDescription description = new()
        {
            Filter = filter,
            AddressU = Clamp(key.AddressU, 1, 5),
            AddressV = Clamp(key.AddressV, 1, 5),
            AddressW = Clamp(key.AddressW, 1, 5),
            MipLodBias = BitConverter.UInt32BitsToSingle(key.LodBias),
            MaxAnisotropy = Math.Clamp(key.MaxAnisotropy, 1, 16),
            ComparisonFunction = 1,
            BorderRed = border[0],
            BorderGreen = border[1],
            BorderBlue = border[2],
            BorderAlpha = border[3],
            MinLod = key.MaxMipLevel,
            MaxLod = key.MipFilter == 0 ? key.MaxMipLevel : float.MaxValue,
        };
        ID3D11SamplerState* created = null;
        HResult.Check(device.Device->CreateSamplerState(&description, &created), "CreateSamplerState");
        samplers[key] = new(created);
        return created;
    }

    private static uint Clamp(uint value, uint lowest, uint highest) => value < lowest || value > highest ? lowest : value;

    public ID3D11Buffer* UploadVertices(void* data, uint size, uint stride, out uint offset)
    {
        return Upload(ref vertexRing, ref vertexRingUsed, ref vertexRingSize, VertexRingSize, BindFlags.VertexBuffer, data, size, stride, out offset);
    }

    public ID3D11Buffer* UploadIndices(void* data, uint size, out uint offset)
    {
        return Upload(ref indexRing, ref indexRingUsed, ref indexRingSize, IndexRingSize, BindFlags.IndexBuffer, data, size, 2, out offset);
    }

    private ID3D11Buffer* Upload(ref ComPtr<ID3D11Buffer> ring, ref uint used, ref uint ringSize, uint initialSize, BindFlags bind, void* data, uint size,
        uint alignment, out uint offset)
    {
        offset = 0;
        if (ring.IsNull || size > ringSize)
        {
            ring.Dispose();
            ringSize = Math.Max(initialSize, (uint)System.Numerics.BitOperations.RoundUpToPowerOf2(size));
            BufferDescription description = new() { ByteWidth = ringSize, Usage = Usage.Dynamic, BindFlags = bind, CpuAccessFlags = CpuAccessFlags.Write };
            ID3D11Buffer* created = null;
            if (!HResult.Check(device.Device->CreateBuffer(&description, null, &created), "CreateBuffer(upload ring)"))
            {
                return null;
            }
            ring = new(created);
            used = ringSize;
        }

        uint start = (used + alignment - 1) / alignment * alignment;
        MapType type = MapType.WriteNoOverwrite;
        if (start + size > ringSize)
        {
            start = 0;
            type = MapType.WriteDiscard;
        }
        MappedSubresource mapped;
        if (!HResult.Check(device.Context->Map(ring.Pointer, 0, type, 0, &mapped), "Map(upload ring)"))
        {
            return null;
        }
        Buffer.MemoryCopy(data, (byte*)mapped.Data + start, size, size);
        device.Context->Unmap(ring.Pointer, 0);
        used = start + size;
        offset = start;
        return ring.Pointer;
    }

    public void Dispose()
    {
        foreach (ComPtr<ID3D11InputLayout> layout in layouts.Values)
        {
            layout.Dispose();
        }
        foreach (ComPtr<ID3D11BlendState> state in blendStates.Values)
        {
            state.Dispose();
        }
        foreach (ComPtr<ID3D11DepthStencilState> state in depthStencilStates.Values)
        {
            state.Dispose();
        }
        foreach (ComPtr<ID3D11RasterizerState> state in rasterizerStates.Values)
        {
            state.Dispose();
        }
        foreach (ComPtr<ID3D11SamplerState> state in samplers.Values)
        {
            state.Dispose();
        }
        layouts.Clear();
        blendStates.Clear();
        depthStencilStates.Clear();
        rasterizerStates.Clear();
        samplers.Clear();
        foreach (ref ComPtr<ID3D11Buffer> buffer in constants.AsSpan())
        {
            buffer.Dispose();
        }
        vertexRing.Dispose();
        indexRing.Dispose();
        defaults.Dispose();
        pixelShader.Dispose();
        vertexShader.Dispose();
    }
}
