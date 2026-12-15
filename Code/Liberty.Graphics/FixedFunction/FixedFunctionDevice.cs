using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Liberty.Graphics.Interop;
using Liberty.Graphics.Shaders;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.FixedFunction;

internal sealed class FixedFunctionDevice : IDisposable
{
    private const uint DefaultsSlot = 1;

    private const uint DefaultNormalOffset = 0;
    private const uint DefaultDiffuseOffset = 12;
    private const uint DefaultSpecularOffset = 16;
    private const uint DefaultTextureOffset = 20;
    private const uint DefaultsSize = 36;

    private const uint VertexRingSize = 4 << 20;
    private const uint IndexRingSize = 1 << 20;

    private readonly GraphicsDevice _device;
    private readonly byte[] _vertexCode;
    private readonly ID3D11VertexShader? _vertexShader;
    private readonly ID3D11PixelShader? _pixelShader;
    private readonly ID3D11Buffer? _defaults;
    private readonly ID3D11Buffer?[] _constants = new ID3D11Buffer?[4];
    private readonly Dictionary<VertexFormat, ID3D11InputLayout?> _layouts = [];
    private readonly Dictionary<BlendKey, ID3D11BlendState?> _blendStates = [];
    private readonly Dictionary<DepthStencilKey, ID3D11DepthStencilState?> _depthStencilStates = [];
    private readonly Dictionary<RasterizerKey, ID3D11RasterizerState?> _rasterizerStates = [];
    private readonly Dictionary<SamplerKey, ID3D11SamplerState?> _samplers = [];
    private readonly UploadRing _vertexRing = new(VertexRingSize, BindFlags.VertexBuffer);
    private readonly UploadRing _indexRing = new(IndexRingSize, BindFlags.IndexBuffer);

    public FixedFunctionDevice(GraphicsDevice device)
    {
        _device = device;
        _vertexCode = ShaderCode.Load("FixedFunction", "VertexMain");
        HResult.Check(device.Device.CreateVertexShader(_vertexCode, out _vertexShader), "CreateVertexShader(FixedFunction)");
        HResult.Check(device.Device.CreatePixelShader(ShaderCode.Load("FixedFunction", "PixelMain"), out _pixelShader), "CreatePixelShader(FixedFunction)");

        byte[] values = new byte[DefaultsSize];
        BinaryPrimitives.WriteUInt32LittleEndian(values.AsSpan((int)DefaultDiffuseOffset), 0xFFFFFFFF);
        BufferDescription defaultsDescription = new() { ByteWidth = DefaultsSize, Usage = Usage.Immutable, BindFlags = BindFlags.VertexBuffer };
        HResult.Check(device.Device.CreateBuffer<byte>(defaultsDescription, values, out _defaults), "CreateBuffer(vertex defaults)");

        HResult.Check(device.Device.CreateConstantBuffer<TransformConstants>(out _constants[FixedFunctionConstants.TransformSlot]), "CreateBuffer(fixed function constants)");
        HResult.Check(device.Device.CreateConstantBuffer<LightingConstants>(out _constants[FixedFunctionConstants.LightingSlot]), "CreateBuffer(fixed function constants)");
        HResult.Check(device.Device.CreateConstantBuffer<PixelConstants>(out _constants[FixedFunctionConstants.PixelSlot]), "CreateBuffer(fixed function constants)");
        HResult.Check(device.Device.CreateConstantBuffer<DrawConstants>(out _constants[FixedFunctionConstants.DrawSlot]), "CreateBuffer(fixed function constants)");
    }

    public bool IsValid => _vertexShader != null && _pixelShader != null && _defaults != null && _constants[FixedFunctionConstants.DrawSlot] != null;

    public void Bind()
    {
        ID3D11DeviceContext context = _device.Context;
        context.VSSetShader(_vertexShader);
        context.PSSetShader(_pixelShader);
        context.VSSetConstantBuffers(0, _constants);
        context.PSSetConstantBuffers(0, _constants);
        context.IASetVertexBuffer(DefaultsSlot, _defaults, 0, 0);
    }

    public void WriteConstants<T>(int index, in T values) where T : unmanaged
    {
        if (_constants[index] is ID3D11Buffer buffer)
        {
            HResult.Check(_device.Context.Write(buffer, values), "Map(constants)");
        }
    }

    public ID3D11InputLayout? Layout(VertexFormat format)
    {
        if (_layouts.TryGetValue(format, out ID3D11InputLayout? layout))
        {
            return layout;
        }

        List<InputElement> elements = [];
        bool rhw = (format & VertexFormat.PositionKindMask) == VertexFormat.XyzRhw;
        Add(elements, "POSITION", 0, rhw ? DxgiFormat.R32G32B32A32Float : DxgiFormat.R32G32B32Float, true, 0);

        uint offset = (uint)format.PositionSize();
        bool hasNormal = (format & VertexFormat.Normal) != 0;
        Add(elements, "NORMAL", 0, DxgiFormat.R32G32B32Float, hasNormal, hasNormal ? offset : DefaultNormalOffset);
        offset += hasNormal ? 12u : 0;
        offset += (format & VertexFormat.PointSize) != 0 ? 4u : 0;
        bool hasDiffuse = (format & VertexFormat.Diffuse) != 0;
        Add(elements, "COLOR", 0, DxgiFormat.R8G8B8A8Unorm, hasDiffuse, hasDiffuse ? offset : DefaultDiffuseOffset);
        offset += hasDiffuse ? 4u : 0;
        bool hasSpecular = (format & VertexFormat.Specular) != 0;
        Add(elements, "COLOR", 1, DxgiFormat.R8G8B8A8Unorm, hasSpecular, hasSpecular ? offset : DefaultSpecularOffset);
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
                Add(elements, "TEXCOORD", (uint)set, DxgiFormat.R32G32B32A32Float, false, DefaultTextureOffset);
            }
        }

        HResult.Check(_device.Device.CreateInputLayout(elements.ToArray(), _vertexCode, out ID3D11InputLayout? created),
            $"CreateInputLayout(FVF 0x{(uint)format:X})");
        _layouts[format] = created;
        return created;
    }

    private static void Add(List<InputElement> elements, string name, uint index, DxgiFormat format, bool fromVertex, uint offset) =>
        elements.Add(new InputElement(name, index, format, fromVertex ? 0u : DefaultsSlot, offset));

    private static DxgiFormat FloatFormat(int count) => count switch
    {
        1 => DxgiFormat.R32Float,
        2 => DxgiFormat.R32G32Float,
        3 => DxgiFormat.R32G32B32Float,
        _ => DxgiFormat.R32G32B32A32Float,
    };

    public ID3D11BlendState? Blend(BlendKey key)
    {
        if (_blendStates.TryGetValue(key, out ID3D11BlendState? state))
        {
            return state;
        }
        (BlendFactor source, BlendFactor destination) = (Supported(key.Source, true), Supported(key.Destination, false));
        if (key.Source == BlendFactor.BothSourceAlpha)
        {
            (source, destination) = (BlendFactor.SourceAlpha, BlendFactor.InverseSourceAlpha);
        }
        else if (key.Source == BlendFactor.BothInverseSourceAlpha)
        {
            (source, destination) = (BlendFactor.InverseSourceAlpha, BlendFactor.SourceAlpha);
        }
        BlendDescription description = new();
        description.RenderTarget[0] = new RenderTargetBlendDescription
        {
            BlendEnable = key.Enable ? 1 : 0,
            SourceBlend = source,
            DestinationBlend = destination,
            BlendOperation = key.Operation is >= BlendOperation.Add and <= BlendOperation.Maximum ? key.Operation : BlendOperation.Add,
            SourceBlendAlpha = BlendFactor.One,
            DestinationBlendAlpha = BlendFactor.Zero,
            BlendOperationAlpha = BlendOperation.Add,
            RenderTargetWriteMask = (byte)(key.WriteMask & 0xF),
        };
        HResult.Check(_device.Device.CreateBlendState(description, out ID3D11BlendState? created), "CreateBlendState");
        _blendStates[key] = created;
        return created;
    }

    private static BlendFactor Supported(BlendFactor factor, bool source) => factor switch
    {
        >= BlendFactor.Zero and <= BlendFactor.InverseSourceAlpha or BlendFactor.DestinationColor or
            BlendFactor.InverseDestinationColor or BlendFactor.SourceAlphaSaturate => factor,
        BlendFactor.DestinationAlpha => BlendFactor.One,
        BlendFactor.InverseDestinationAlpha => BlendFactor.Zero,
        _ => source ? BlendFactor.One : BlendFactor.Zero,
    };

    public ID3D11DepthStencilState? DepthStencil(DepthStencilKey key)
    {
        if (_depthStencilStates.TryGetValue(key, out ID3D11DepthStencilState? state))
        {
            return state;
        }
        DepthStencilOperationDescription face = new()
        {
            StencilFailOperation = Clamp(key.Fail, StencilOperation.Keep, StencilOperation.Decrement),
            StencilDepthFailOperation = Clamp(key.DepthFail, StencilOperation.Keep, StencilOperation.Decrement),
            StencilPassOperation = Clamp(key.Pass, StencilOperation.Keep, StencilOperation.Decrement),
            StencilFunction = Clamp(key.Function, CompareFunction.Never, CompareFunction.Always),
        };
        DepthStencilDescription description = new()
        {
            DepthEnable = key.DepthEnable ? 1 : 0,
            DepthWriteMask = key.DepthWrite ? 1u : 0u,
            DepthFunction = Clamp(key.DepthFunction, CompareFunction.Never, CompareFunction.Always),
            StencilEnable = key.StencilEnable ? 1 : 0,
            StencilReadMask = key.ReadMask,
            StencilWriteMask = key.WriteMask,
            FrontFace = face,
            BackFace = face,
        };
        HResult.Check(_device.Device.CreateDepthStencilState(description, out ID3D11DepthStencilState? created), "CreateDepthStencilState");
        _depthStencilStates[key] = created;
        return created;
    }

    public ID3D11RasterizerState? Rasterizer(RasterizerKey key)
    {
        if (_rasterizerStates.TryGetValue(key, out ID3D11RasterizerState? state))
        {
            return state;
        }
        RasterizerDescription description = new()
        {
            FillMode = key.FillMode == FillMode.Wireframe ? FillMode.Wireframe : FillMode.Solid,
            CullMode = Clamp(key.CullMode, CullMode.None, CullMode.CounterClockwise),
            DepthBias = key.DepthBias,
            DepthClipEnable = 1,
        };
        HResult.Check(_device.Device.CreateRasterizerState(description, out ID3D11RasterizerState? created), "CreateRasterizerState");
        _rasterizerStates[key] = created;
        return created;
    }

    public ID3D11SamplerState? Sampler(SamplerKey key)
    {
        if (_samplers.TryGetValue(key, out ID3D11SamplerState? state))
        {
            return state;
        }
        bool anisotropic = key.MinFilter == TextureFilter.Anisotropic || key.MagFilter == TextureFilter.Anisotropic;
        uint filter = anisotropic ? SamplerDescription.FilterAnisotropic :
            (key.MinFilter == TextureFilter.Linear ? SamplerDescription.FilterMinLinear : 0) |
            (key.MagFilter == TextureFilter.Linear ? SamplerDescription.FilterMagLinear : 0) |
            (key.MipFilter >= TextureFilter.Linear ? SamplerDescription.FilterMipLinear : 0);
        float[] border = GraphicsDevice.ColorToFloats(key.BorderColor);
        SamplerDescription description = new()
        {
            Filter = filter,
            AddressU = Clamp(key.AddressU, TextureAddress.Wrap, TextureAddress.MirrorOnce),
            AddressV = Clamp(key.AddressV, TextureAddress.Wrap, TextureAddress.MirrorOnce),
            AddressW = Clamp(key.AddressW, TextureAddress.Wrap, TextureAddress.MirrorOnce),
            MipLodBias = BitConverter.UInt32BitsToSingle(key.LodBias),
            MaxAnisotropy = Math.Clamp(key.MaxAnisotropy, 1, 16),
            ComparisonFunction = CompareFunction.Never,
            BorderRed = border[0],
            BorderGreen = border[1],
            BorderBlue = border[2],
            BorderAlpha = border[3],
            MinLod = key.MaxMipLevel,
            MaxLod = key.MipFilter == TextureFilter.None ? key.MaxMipLevel : float.MaxValue,
        };
        HResult.Check(_device.Device.CreateSamplerState(description, out ID3D11SamplerState? created), "CreateSamplerState");
        _samplers[key] = created;
        return created;
    }

    private static T Clamp<T>(T value, T lowest, T highest) where T : struct, Enum =>
        Comparer<T>.Default.Compare(value, lowest) < 0 || Comparer<T>.Default.Compare(value, highest) > 0 ? lowest : value;

    public ID3D11Buffer? UploadVertices(ReadOnlySpan<byte> vertices, uint stride, out uint offset) =>
        _vertexRing.Upload(_device, vertices, (uint)vertices.Length, stride, out offset);

    public ID3D11Buffer? UploadIndices(ReadOnlySpan<ushort> indices, out uint offset) =>
        _indexRing.Upload(_device, indices, (uint)indices.Length * sizeof(ushort), sizeof(ushort), out offset);

    public void Dispose()
    {
        foreach (ID3D11InputLayout? layout in _layouts.Values)
        {
            layout?.Dispose();
        }
        foreach (ID3D11BlendState? state in _blendStates.Values)
        {
            state?.Dispose();
        }
        foreach (ID3D11DepthStencilState? state in _depthStencilStates.Values)
        {
            state?.Dispose();
        }
        foreach (ID3D11RasterizerState? state in _rasterizerStates.Values)
        {
            state?.Dispose();
        }
        foreach (ID3D11SamplerState? state in _samplers.Values)
        {
            state?.Dispose();
        }
        _layouts.Clear();
        _blendStates.Clear();
        _depthStencilStates.Clear();
        _rasterizerStates.Clear();
        _samplers.Clear();
        foreach (ID3D11Buffer? buffer in _constants)
        {
            buffer?.Dispose();
        }
        _vertexRing.Dispose();
        _indexRing.Dispose();
        _defaults?.Dispose();
        _pixelShader?.Dispose();
        _vertexShader?.Dispose();
    }

    private sealed class UploadRing(uint initialSize, BindFlags bind) : IDisposable
    {
        private ID3D11Buffer? _ring;
        private uint _used;
        private uint _size;

        public ID3D11Buffer? Upload<T>(GraphicsDevice device, ReadOnlySpan<T> values, uint length, uint alignment, out uint offset) where T : unmanaged
        {
            offset = 0;
            if (_ring == null || length > _size)
            {
                _ring?.Dispose();
                _ring = null;
                _size = Math.Max(initialSize, (uint)System.Numerics.BitOperations.RoundUpToPowerOf2(length));
                BufferDescription description = new() { ByteWidth = _size, Usage = Usage.Dynamic, BindFlags = bind, CpuAccessFlags = CpuAccessFlags.Write };
                if (!HResult.Check(device.Device.CreateBuffer(description, out _ring), "CreateBuffer(upload ring)") || _ring == null)
                {
                    return null;
                }
                _used = _size;
            }

            uint start = (_used + alignment - 1) / alignment * alignment;
            MapType type = MapType.WriteNoOverwrite;
            if (start + length > _size)
            {
                start = 0;
                type = MapType.WriteDiscard;
            }
            if (!HResult.Check(device.Context.Write(_ring, type, start, values), "Map(upload ring)"))
            {
                return null;
            }
            _used = start + length;
            offset = start;
            return _ring;
        }

        public void Dispose()
        {
            _ring?.Dispose();
            _ring = null;
        }
    }
}
