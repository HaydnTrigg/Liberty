using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Liberty.Graphics.Interop;
using Liberty.Graphics.Shaders;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.FixedFunction;

internal readonly record struct BlendKey(bool Enable, uint Source, uint Destination, uint Operation, uint WriteMask);

internal readonly record struct DepthStencilKey(bool DepthEnable, bool DepthWrite, uint DepthFunction, bool StencilEnable, uint Fail, uint DepthFail,
    uint Pass, uint Function, byte ReadMask, byte WriteMask);

internal readonly record struct RasterizerKey(uint FillMode, uint CullMode, int DepthBias);

internal readonly record struct SamplerKey(uint MinFilter, uint MagFilter, uint MipFilter, uint AddressU, uint AddressV, uint AddressW,
    uint BorderColor, uint MaxMipLevel, uint LodBias, uint MaxAnisotropy);

internal sealed class FixedFunctionDevice : IDisposable
{
    private const uint DefaultNormal = 0;
    private const uint DefaultDiffuse = 12;
    private const uint DefaultSpecular = 16;
    private const uint DefaultTexture = 20;
    private const uint DefaultsSize = 36;

    private const uint VertexRingSize = 4 << 20;
    private const uint IndexRingSize = 1 << 20;

    private readonly GraphicsDevice device;
    private readonly byte[] vertexCode;
    private readonly ID3D11VertexShader? vertexShader;
    private readonly ID3D11PixelShader? pixelShader;
    private readonly ID3D11Buffer? defaults;
    private readonly ID3D11Buffer?[] constants = new ID3D11Buffer?[4];
    private readonly Dictionary<VertexFormat, ID3D11InputLayout?> layouts = [];
    private readonly Dictionary<BlendKey, ID3D11BlendState?> blendStates = [];
    private readonly Dictionary<DepthStencilKey, ID3D11DepthStencilState?> depthStencilStates = [];
    private readonly Dictionary<RasterizerKey, ID3D11RasterizerState?> rasterizerStates = [];
    private readonly Dictionary<SamplerKey, ID3D11SamplerState?> samplers = [];
    private readonly UploadRing vertexRing = new(VertexRingSize, BindFlags.VertexBuffer);
    private readonly UploadRing indexRing = new(IndexRingSize, BindFlags.IndexBuffer);

    public FixedFunctionDevice(GraphicsDevice device)
    {
        this.device = device;
        vertexCode = ShaderCode.Load("FixedFunction", "VertexMain");
        HResult.Check(device.Device.CreateVertexShader(vertexCode, out vertexShader), "CreateVertexShader(FixedFunction)");
        HResult.Check(device.Device.CreatePixelShader(ShaderCode.Load("FixedFunction", "PixelMain"), out pixelShader), "CreatePixelShader(FixedFunction)");

        byte[] values = new byte[DefaultsSize];
        BinaryPrimitives.WriteUInt32LittleEndian(values.AsSpan((int)DefaultDiffuse), 0xFFFFFFFF);
        BufferDescription defaultsDescription = new() { ByteWidth = DefaultsSize, Usage = Usage.Immutable, BindFlags = BindFlags.VertexBuffer };
        HResult.Check(device.Device.CreateBuffer<byte>(defaultsDescription, values, out defaults), "CreateBuffer(vertex defaults)");

        HResult.Check(device.Device.CreateConstantBuffer<TransformConstants>(out constants[0]), "CreateBuffer(fixed function constants)");
        HResult.Check(device.Device.CreateConstantBuffer<LightingConstants>(out constants[1]), "CreateBuffer(fixed function constants)");
        HResult.Check(device.Device.CreateConstantBuffer<PixelConstants>(out constants[2]), "CreateBuffer(fixed function constants)");
        HResult.Check(device.Device.CreateConstantBuffer<DrawConstants>(out constants[3]), "CreateBuffer(fixed function constants)");
    }

    public bool IsValid => vertexShader != null && pixelShader != null && defaults != null && constants[3] != null;

    public void Bind()
    {
        ID3D11DeviceContext context = device.Context;
        context.VSSetShader(vertexShader);
        context.PSSetShader(pixelShader);
        context.VSSetConstantBuffers(0, constants);
        context.PSSetConstantBuffers(0, constants);
        context.IASetVertexBuffer(1, defaults, 0, 0);
    }

    public void WriteConstants<T>(int index, in T values) where T : unmanaged
    {
        if (constants[index] is ID3D11Buffer buffer)
        {
            HResult.Check(device.Context.Write(buffer, values), "Map(constants)");
        }
    }

    public ID3D11InputLayout? Layout(VertexFormat format)
    {
        if (layouts.TryGetValue(format, out ID3D11InputLayout? layout))
        {
            return layout;
        }

        List<InputElement> elements = [];
        bool rhw = (format & VertexFormat.PositionKindMask) == VertexFormat.XyzRhw;
        Add(elements, "POSITION", 0, rhw ? DxgiFormat.R32G32B32A32Float : DxgiFormat.R32G32B32Float, true, 0);

        uint offset = (uint)format.PositionSize();
        bool hasNormal = (format & VertexFormat.Normal) != 0;
        Add(elements, "NORMAL", 0, DxgiFormat.R32G32B32Float, hasNormal, hasNormal ? offset : DefaultNormal);
        offset += hasNormal ? 12u : 0;
        offset += (format & VertexFormat.PointSize) != 0 ? 4u : 0;
        bool hasDiffuse = (format & VertexFormat.Diffuse) != 0;
        Add(elements, "COLOR", 0, DxgiFormat.R8G8B8A8Unorm, hasDiffuse, hasDiffuse ? offset : DefaultDiffuse);
        offset += hasDiffuse ? 4u : 0;
        bool hasSpecular = (format & VertexFormat.Specular) != 0;
        Add(elements, "COLOR", 1, DxgiFormat.R8G8B8A8Unorm, hasSpecular, hasSpecular ? offset : DefaultSpecular);
        offset += hasSpecular ? 4u : 0;

        int sets = format.TextureSets();
        for (int set = 0; set < FixedFunctionConstants.Stages; set++)
        {
            if (set < sets)
            {
                int size = format.TextureSetSize(set);
                Add(elements, "TEXCOORD", (uint)set, FloatFormat(size), true, offset);
                offset += (uint)size * 4;
            }
            else
            {
                Add(elements, "TEXCOORD", (uint)set, DxgiFormat.R32G32B32A32Float, false, DefaultTexture);
            }
        }

        HResult.Check(device.Device.CreateInputLayout(elements.ToArray(), vertexCode, out ID3D11InputLayout? created),
            $"CreateInputLayout(FVF 0x{(uint)format:X})");
        layouts[format] = created;
        return created;
    }

    private static void Add(List<InputElement> elements, string name, uint index, DxgiFormat format, bool fromVertex, uint offset) =>
        elements.Add(new InputElement(name, index, format, fromVertex ? 0u : 1u, offset));

    private static DxgiFormat FloatFormat(int count) => count switch
    {
        1 => DxgiFormat.R32Float,
        2 => DxgiFormat.R32G32Float,
        3 => DxgiFormat.R32G32B32Float,
        _ => DxgiFormat.R32G32B32A32Float,
    };

    public ID3D11BlendState? Blend(BlendKey key)
    {
        if (blendStates.TryGetValue(key, out ID3D11BlendState? state))
        {
            return state;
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
        HResult.Check(device.Device.CreateBlendState(description, out ID3D11BlendState? created), "CreateBlendState");
        blendStates[key] = created;
        return created;
    }

    private static uint BlendFactor(uint factor, bool source) => factor switch
    {
        >= 1 and <= 6 or 9 or 10 or 11 => factor,
        7 => 2,
        8 => 1,
        _ => source ? 2u : 1u,
    };

    public ID3D11DepthStencilState? DepthStencil(DepthStencilKey key)
    {
        if (depthStencilStates.TryGetValue(key, out ID3D11DepthStencilState? state))
        {
            return state;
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
        HResult.Check(device.Device.CreateDepthStencilState(description, out ID3D11DepthStencilState? created), "CreateDepthStencilState");
        depthStencilStates[key] = created;
        return created;
    }

    public ID3D11RasterizerState? Rasterizer(RasterizerKey key)
    {
        if (rasterizerStates.TryGetValue(key, out ID3D11RasterizerState? state))
        {
            return state;
        }
        RasterizerDescription description = new()
        {
            FillMode = key.FillMode == 2 ? 2u : 3u,
            CullMode = Clamp(key.CullMode, 1, 3),
            DepthBias = key.DepthBias,
            DepthClipEnable = 1,
        };
        HResult.Check(device.Device.CreateRasterizerState(description, out ID3D11RasterizerState? created), "CreateRasterizerState");
        rasterizerStates[key] = created;
        return created;
    }

    public ID3D11SamplerState? Sampler(SamplerKey key)
    {
        if (samplers.TryGetValue(key, out ID3D11SamplerState? state))
        {
            return state;
        }
        bool anisotropic = key.MinFilter == 3 || key.MagFilter == 3;
        uint filter = anisotropic ? 0x55u :
            (key.MinFilter == 2 ? 0x10u : 0) | (key.MagFilter == 2 ? 0x4u : 0) | (key.MipFilter >= 2 ? 0x1u : 0);
        float[] border = GraphicsDevice.ColorToFloats(key.BorderColor);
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
        HResult.Check(device.Device.CreateSamplerState(description, out ID3D11SamplerState? created), "CreateSamplerState");
        samplers[key] = created;
        return created;
    }

    private static uint Clamp(uint value, uint lowest, uint highest) => value < lowest || value > highest ? lowest : value;

    public ID3D11Buffer? UploadVertices(ReadOnlySpan<byte> data, uint stride, out uint offset) =>
        vertexRing.Upload(device, data, (uint)data.Length, stride, out offset);

    public ID3D11Buffer? UploadIndices(ReadOnlySpan<ushort> indices, out uint offset) =>
        indexRing.Upload(device, indices, (uint)indices.Length * sizeof(ushort), sizeof(ushort), out offset);

    public void Dispose()
    {
        foreach (ID3D11InputLayout? layout in layouts.Values)
        {
            layout?.Dispose();
        }
        foreach (ID3D11BlendState? state in blendStates.Values)
        {
            state?.Dispose();
        }
        foreach (ID3D11DepthStencilState? state in depthStencilStates.Values)
        {
            state?.Dispose();
        }
        foreach (ID3D11RasterizerState? state in rasterizerStates.Values)
        {
            state?.Dispose();
        }
        foreach (ID3D11SamplerState? state in samplers.Values)
        {
            state?.Dispose();
        }
        layouts.Clear();
        blendStates.Clear();
        depthStencilStates.Clear();
        rasterizerStates.Clear();
        samplers.Clear();
        foreach (ID3D11Buffer? buffer in constants)
        {
            buffer?.Dispose();
        }
        vertexRing.Dispose();
        indexRing.Dispose();
        defaults?.Dispose();
        pixelShader?.Dispose();
        vertexShader?.Dispose();
    }

    private sealed class UploadRing(uint initialSize, BindFlags bind) : IDisposable
    {
        private ID3D11Buffer? ring;
        private uint used;
        private uint size;

        public ID3D11Buffer? Upload<T>(GraphicsDevice device, ReadOnlySpan<T> data, uint length, uint alignment, out uint offset) where T : unmanaged
        {
            offset = 0;
            if (ring == null || length > size)
            {
                ring?.Dispose();
                ring = null;
                size = Math.Max(initialSize, (uint)System.Numerics.BitOperations.RoundUpToPowerOf2(length));
                BufferDescription description = new() { ByteWidth = size, Usage = Usage.Dynamic, BindFlags = bind, CpuAccessFlags = CpuAccessFlags.Write };
                if (!HResult.Check(device.Device.CreateBuffer(description, out ring), "CreateBuffer(upload ring)"))
                {
                    return null;
                }
                used = size;
            }

            uint start = (used + alignment - 1) / alignment * alignment;
            MapType type = MapType.WriteNoOverwrite;
            if (start + length > size)
            {
                start = 0;
                type = MapType.WriteDiscard;
            }
            if (!HResult.Check(device.Context.Write(ring!, type, start, data), "Map(upload ring)"))
            {
                return null;
            }
            used = start + length;
            offset = start;
            return ring;
        }

        public void Dispose()
        {
            ring?.Dispose();
            ring = null;
        }
    }
}
