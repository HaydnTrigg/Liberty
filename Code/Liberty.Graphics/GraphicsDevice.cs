using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using Liberty.Graphics.Interop;
using Liberty.Graphics.Shaders;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Graphics;

internal sealed class GraphicsDevice : IDisposable
{
    private const DxgiFormat ColorFormat = DxgiFormat.B8G8R8A8Unorm;
    private const DxgiFormat DepthFormat = DxgiFormat.D24UnormS8Uint;

    private IDXGIFactory2? _factory;

    private IDXGISwapChain1? _swapChain;
    private ID3D11RenderTargetView? _backBufferTarget;
    private nint _window;
    private uint _swapWidth;
    private uint _swapHeight;

    private ID3D11Texture2D? _colorTexture;
    private ID3D11RenderTargetView? _colorTarget;
    private ID3D11ShaderResourceView? _colorView;
    private ID3D11Texture2D? _depthTexture;
    private ID3D11DepthStencilView? _depthView;
    private ID3D11Texture2D? _readback;

    private ID3D11VertexShader? _screenVertexShader;
    private ID3D11PixelShader? _presentPixelShader;
    private ID3D11PixelShader? _clearPixelShader;
    private ID3D11Texture2D? _gammaTexture;
    private ID3D11ShaderResourceView? _gammaView;
    private ID3D11SamplerState? _pointSampler;
    private ID3D11SamplerState? _linearSampler;
    private ID3D11Buffer? _clearValues;
    private ID3D11RasterizerState? _screenRasterizer;
    private ID3D11DepthStencilState? _noDepth;
    private ID3D11BlendState? _noColorWrites;
    private readonly ID3D11DepthStencilState?[] _clearDepthStencil = new ID3D11DepthStencilState?[2];

    private const int ResizeFailed = HResult.Fail;

    private static readonly DepthStencilOperationDescription s_keepStencil = new()
    {
        StencilFailOperation = StencilOperation.Keep,
        StencilDepthFailOperation = StencilOperation.Keep,
        StencilPassOperation = StencilOperation.Keep,
        StencilFunction = CompareFunction.Always,
    };

    private GraphicsDevice(ID3D11Device device, ID3D11DeviceContext context, int featureLevel)
    {
        Device = device;
        Context = context;
        FeatureLevel = featureLevel;
    }

    public ID3D11Device Device { get; }

    public ID3D11DeviceContext Context { get; }

    private ID3D11Buffer ClearValues => _clearValues ?? throw new InvalidOperationException("The clear pass has no constants.");

    public int FeatureLevel { get; }

    public uint MaxTextureSize => FeatureLevel >= Direct3D11.FeatureLevel110 ? 16384u : 8192u;

    public List<OutputMode> Modes { get; } = [];

    public uint Width { get; private set; }

    public uint Height { get; private set; }

    public static GraphicsDevice? Create(bool debug)
    {
        GraphicsDevice? device = CreateDevice(Direct3D11.DriverTypeHardware, debug) ?? CreateDevice(Direct3D11.DriverTypeWarp, debug);
        if (device == null)
        {
            return null;
        }
        if (!device.Initialize())
        {
            device.Dispose();
            return null;
        }
        return device;
    }

    public bool CanSample(DxgiFormat format)
    {
        const uint Needed = ID3D11Device.FormatSupportTexture2D | ID3D11Device.FormatSupportShaderSample;
        return Device.CheckFormatSupport(format, out uint support) >= 0 && (support & Needed) == Needed;
    }

    private static GraphicsDevice? CreateDevice(int driverType, bool debug)
    {
        ReadOnlySpan<int> levels = [Direct3D11.FeatureLevel110, Direct3D11.FeatureLevel101, Direct3D11.FeatureLevel100];
        uint flags = Direct3D11.CreateDeviceBgraSupport | (debug ? Direct3D11.CreateDeviceDebug : 0);
        int result = Direct3D11.CreateDevice(driverType, flags, levels, out ID3D11Device? createdDevice, out int level, out ID3D11DeviceContext? createdContext);
        if (result < 0 && debug)
        {
            Log.Warning($"Direct3D 11's debug layer is not available (0x{result:X8})");
            flags &= ~Direct3D11.CreateDeviceDebug;
            result = Direct3D11.CreateDevice(driverType, flags, levels, out createdDevice, out level, out createdContext);
        }
        if (!HResult.Check(result, $"D3D11CreateDevice (driver type {driverType})") || createdDevice == null || createdContext == null)
        {
            createdContext?.Dispose();
            createdDevice?.Dispose();
            return null;
        }
        Log.Notice($"Liberty.Graphics: Direct3D 11 device, feature level {level >> 12}_{(level >> 8) & 0xF}{(driverType == Direct3D11.DriverTypeWarp ? " (WARP)" : "")}");
        return new GraphicsDevice(createdDevice, createdContext, level);
    }

    private bool Initialize()
    {
        using IDXGIDevice? dxgiDevice = Device.QueryInterface<IDXGIDevice>();
        IDXGIAdapter? adapter = null;
        if (dxgiDevice == null || !HResult.Check(dxgiDevice.GetAdapter(out adapter), "IDXGIDevice.GetAdapter") || adapter == null)
        {
            adapter?.Dispose();
            return false;
        }
        using IDXGIAdapter ownedAdapter = adapter;
        if (!HResult.Check(ownedAdapter.GetParent(out _factory), "IDXGIAdapter.GetParent(IDXGIFactory2)"))
        {
            return false;
        }
        ReadModes(ownedAdapter);

        HResult.Check(Device.CreateVertexShader(ShaderCode.Load("Screen", "ScreenVertexMain"), out _screenVertexShader), "CreateVertexShader(Screen)");
        HResult.Check(Device.CreatePixelShader(ShaderCode.Load("Screen", "PresentPixelMain"), out _presentPixelShader), "CreatePixelShader(Present)");
        HResult.Check(Device.CreatePixelShader(ShaderCode.Load("Screen", "ClearPixelMain"), out _clearPixelShader), "CreatePixelShader(Clear)");

        Texture2DDescription rampDescription = new()
        {
            Width = 256,
            Height = 1,
            MipLevels = 1,
            ArraySize = 1,
            Format = DxgiFormat.R16G16B16A16Unorm,
            SampleDesc = new SampleDescription { Count = 1 },
            Usage = Usage.Default,
            BindFlags = BindFlags.ShaderResource,
        };
        HResult.Check(Device.CreateTexture2D(rampDescription, out _gammaTexture), "CreateTexture2D(gamma ramp)");
        if (_gammaTexture != null)
        {
            HResult.Check(Device.CreateShaderResourceView(_gammaTexture, out _gammaView), "CreateShaderResourceView(gamma ramp)");
        }

        _pointSampler = CreateSampler(SamplerDescription.FilterPoint);
        _linearSampler = CreateSampler(SamplerDescription.FilterLinear);

        BufferDescription valuesDescription = new() { ByteWidth = 32, Usage = Usage.Default, BindFlags = BindFlags.ConstantBuffer };
        HResult.Check(Device.CreateBuffer(valuesDescription, out _clearValues), "CreateBuffer(clear values)");

        RasterizerDescription rasterizer = new() { FillMode = FillMode.Solid, CullMode = CullMode.None, DepthClipEnable = 1 };
        HResult.Check(Device.CreateRasterizerState(rasterizer, out _screenRasterizer), "CreateRasterizerState(screen)");

        DepthStencilDescription depth = new() { DepthFunction = CompareFunction.Always, FrontFace = s_keepStencil, BackFace = s_keepStencil };
        HResult.Check(Device.CreateDepthStencilState(depth, out _noDepth), "CreateDepthStencilState(none)");

        BlendDescription blend = new();
        blend.RenderTarget[0].SourceBlend = BlendFactor.One;
        blend.RenderTarget[0].DestinationBlend = BlendFactor.Zero;
        blend.RenderTarget[0].BlendOperation = BlendOperation.Add;
        blend.RenderTarget[0].SourceBlendAlpha = BlendFactor.One;
        blend.RenderTarget[0].DestinationBlendAlpha = BlendFactor.Zero;
        blend.RenderTarget[0].BlendOperationAlpha = BlendOperation.Add;
        HResult.Check(Device.CreateBlendState(blend, out _noColorWrites), "CreateBlendState(no colour)");

        SetGammaRamp(null);
        return _screenVertexShader != null && _presentPixelShader != null && _clearPixelShader != null && _gammaView != null;
    }

    private ID3D11SamplerState? CreateSampler(uint filter)
    {
        SamplerDescription description = new() { Filter = filter, AddressU = TextureAddress.Clamp, AddressV = TextureAddress.Clamp, AddressW = TextureAddress.Clamp, ComparisonFunction = CompareFunction.Never, MaxLod = float.MaxValue };
        HResult.Check(Device.CreateSamplerState(description, out ID3D11SamplerState? sampler), "CreateSamplerState(screen)");
        return sampler;
    }

    private void ReadModes(IDXGIAdapter adapter)
    {
        if (adapter.EnumOutputs(0, out IDXGIOutput? found) < 0 || found == null)
        {
            found?.Dispose();
            return;
        }
        using IDXGIOutput output = found;
        foreach (ModeDescription mode in output.GetDisplayModeList(ColorFormat, 0) ?? [])
        {
            uint refresh = mode.RefreshRate.Denominator == 0 ? 0 :
                (uint)Math.Round((double)mode.RefreshRate.Numerator / mode.RefreshRate.Denominator);
            OutputMode entry = new(mode.Width, mode.Height, refresh);
            if (!Modes.Contains(entry))
            {
                Modes.Add(entry);
            }
        }
    }

    public bool CreateTargets(nint targetWindow, uint width, uint height)
    {
        DestroyTargets();
        Width = width;
        Height = height;

        Texture2DDescription colorDescription = new()
        {
            Width = width,
            Height = height,
            MipLevels = 1,
            ArraySize = 1,
            Format = ColorFormat,
            SampleDesc = new SampleDescription { Count = 1 },
            Usage = Usage.Default,
            BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
        };
        if (!HResult.Check(Device.CreateTexture2D(colorDescription, out _colorTexture), $"CreateTexture2D(render target {width} x {height})") || _colorTexture == null)
        {
            DestroyTargets();
            return false;
        }
        HResult.Check(Device.CreateRenderTargetView(_colorTexture, out _colorTarget), "CreateRenderTargetView");
        HResult.Check(Device.CreateShaderResourceView(_colorTexture, out _colorView), "CreateShaderResourceView(render target)");

        Texture2DDescription depthDescription = colorDescription with { Format = DepthFormat, BindFlags = BindFlags.DepthStencil };
        if (!HResult.Check(Device.CreateTexture2D(depthDescription, out _depthTexture), "CreateTexture2D(depth)") || _depthTexture == null)
        {
            DestroyTargets();
            return false;
        }
        HResult.Check(Device.CreateDepthStencilView(_depthTexture, out _depthView), "CreateDepthStencilView");

        if (targetWindow != 0 && !CreateSwapChain(targetWindow))
        {
            DestroyTargets();
            return false;
        }
        BindTargets();
        return _colorTarget != null && _colorView != null && _depthView != null;
    }

    private bool CreateSwapChain(nint targetWindow)
    {
        _window = targetWindow;
        (uint width, uint height) = ClientSize();
        SwapChainDescription description = new()
        {
            Width = width,
            Height = height,
            Format = ColorFormat,
            SampleDesc = new SampleDescription { Count = 1 },
            BufferUsage = SwapChainDescription.UsageRenderTargetOutput,
            BufferCount = 2,
            Scaling = SwapChainDescription.ScalingNone,
            SwapEffect = SwapChainDescription.SwapEffectFlipDiscard,
        };
        if (_factory == null || !HResult.Check(_factory.CreateSwapChainForHwnd(Device, targetWindow, description, out _swapChain), "CreateSwapChainForHwnd") || _swapChain == null)
        {
            return false;
        }
        _factory.MakeWindowAssociation(targetWindow, IDXGIFactory2.NoWindowChanges | IDXGIFactory2.NoAltEnter);
        _swapWidth = width;
        _swapHeight = height;
        return CreateBackBufferTarget(_swapChain);
    }

    private bool CreateBackBufferTarget(IDXGISwapChain1 swapChain)
    {
        if (!HResult.Check(swapChain.GetBuffer(0, out ID3D11Texture2D? buffer), "IDXGISwapChain.GetBuffer") || buffer == null)
        {
            buffer?.Dispose();
            return false;
        }
        using ID3D11Texture2D backBuffer = buffer;
        return HResult.Check(Device.CreateRenderTargetView(backBuffer, out _backBufferTarget), "CreateRenderTargetView(back buffer)");
    }

    private (uint Width, uint Height) ClientSize()
    {
        User32.GetClientRect(_window, out Rect client);
        return ((uint)Math.Max(1, client.Right), (uint)Math.Max(1, client.Bottom));
    }

    public void DestroyTargets()
    {
        Context.ClearState();
        Context.Flush();
        Release(ref _backBufferTarget);
        Release(ref _swapChain);
        Release(ref _colorView);
        Release(ref _colorTarget);
        Release(ref _colorTexture);
        Release(ref _depthView);
        Release(ref _depthTexture);
        Release(ref _readback);
        _window = 0;
        Width = 0;
        Height = 0;
    }

    private static void Release<T>(ref T? reference) where T : ComObject
    {
        reference?.Dispose();
        reference = null;
    }

    public void BindTargets() => Context.OMSetRenderTargets([_colorTarget], _depthView);

    public void ClearWhole(bool clearColor, bool clearDepth, uint color, float depth)
    {
        if (clearColor)
        {
            Context.ClearRenderTargetView(_colorTarget, ColorOf(color));
        }
        if (clearDepth)
        {
            Context.ClearDepthStencilView(_depthView, ID3D11DeviceContext.ClearDepth, depth, 0);
        }
    }

    public void ClearArea(PixelRectangle area, bool clearColor, bool clearDepth, uint color, float depth)
    {
        float[] values = new float[8];
        ColorOf(color).CopyTo(values);
        values[4] = depth;
        Context.UpdateSubresource<float>(ClearValues, 0, values, 0);

        int stateIndex = clearDepth ? 1 : 0;
        if (_clearDepthStencil[stateIndex] == null)
        {
            DepthStencilDescription description = new()
            {
                DepthEnable = clearDepth ? 1 : 0,
                DepthWriteMask = 1,
                DepthFunction = CompareFunction.Always,
            };
            HResult.Check(Device.CreateDepthStencilState(description, out _clearDepthStencil[stateIndex]), "CreateDepthStencilState(clear)");
        }

        Viewport viewport = new()
        {
            TopLeftX = area.Left,
            TopLeftY = area.Top,
            Width = area.Right - area.Left,
            Height = area.Bottom - area.Top,
            MinDepth = 0,
            MaxDepth = 1,
        };
        ID3D11DeviceContext immediate = Context;
        immediate.RSSetViewport(viewport);
        immediate.RSSetState(_screenRasterizer);
        immediate.OMSetBlendState(clearColor ? null : _noColorWrites, ID3D11DeviceContext.AllSamples);
        immediate.OMSetDepthStencilState(_clearDepthStencil[stateIndex], 0);
        immediate.IASetInputLayout(null);
        immediate.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        immediate.VSSetShader(_screenVertexShader);
        immediate.PSSetShader(_clearPixelShader);
        immediate.PSSetConstantBuffers(0, [_clearValues]);
        immediate.Draw(3, 0);
    }

    public void SetGammaRamp(ushort[]? ramp)
    {
        if (_gammaTexture == null)
        {
            return;
        }
        ushort[] texels = new ushort[256 * 4];
        for (int entry = 0; entry < 256; entry++)
        {
            for (int channel = 0; channel < 3; channel++)
            {
                texels[entry * 4 + channel] = ramp != null ? ramp[channel * 256 + entry] : (ushort)(entry * 257);
            }
            texels[entry * 4 + 3] = 0xFFFF;
        }
        Context.UpdateSubresource<ushort>(_gammaTexture, 0, texels, 256 * 8);
    }

    public int Present(uint syncInterval)
    {
        if (_swapChain == null)
        {
            return HResult.Ok;
        }

        (uint width, uint height) = ClientSize();
        if (width != _swapWidth || height != _swapHeight)
        {
            Context.OMSetRenderTargets([], null);
            Release(ref _backBufferTarget);
            if (!HResult.Check(_swapChain.ResizeBuffers(0, width, height, DxgiFormat.Unknown, 0), "IDXGISwapChain.ResizeBuffers") ||
                !CreateBackBufferTarget(_swapChain))
            {
                return ResizeFailed;
            }
            _swapWidth = width;
            _swapHeight = height;
        }

        ID3D11DeviceContext immediate = Context;
        immediate.OMSetRenderTargets([_backBufferTarget], null);
        immediate.ClearRenderTargetView(_backBufferTarget, new Vector4(0, 0, 0, 1));

        Rectangle area = RenderRectangle(width, height);
        Viewport viewport = new() { TopLeftX = area.X, TopLeftY = area.Y, Width = area.Width, Height = area.Height, MinDepth = 0, MaxDepth = 1 };
        ID3D11SamplerState? sampler = area.Width == Width && area.Height == Height ? _pointSampler : _linearSampler;
        immediate.RSSetViewport(viewport);
        immediate.RSSetState(_screenRasterizer);
        immediate.OMSetBlendState(null, ID3D11DeviceContext.AllSamples);
        immediate.OMSetDepthStencilState(_noDepth, 0);
        immediate.IASetInputLayout(null);
        immediate.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        immediate.VSSetShader(_screenVertexShader);
        immediate.PSSetShader(_presentPixelShader);
        immediate.PSSetShaderResources(0, [_colorView, _gammaView]);
        immediate.PSSetSamplers(0, [sampler]);
        immediate.Draw(3, 0);

        immediate.PSSetShaderResources(0, [null, null]);
        int result = _swapChain.Present(syncInterval, 0);
        BindTargets();
        return result;
    }

    private Rectangle RenderRectangle(uint clientWidth, uint clientHeight)
    {
        GameWindow? gameWindow = GameWindow.Main;
        if (gameWindow != null && gameWindow.Handle == _window)
        {
            return gameWindow.RenderRectangle;
        }
        return new Rectangle(0, 0, (int)clientWidth, (int)clientHeight);
    }

    public byte[]? ReadFrame()
    {
        if (_colorTexture == null)
        {
            return null;
        }
        if (_readback == null)
        {
            Texture2DDescription description = new()
            {
                Width = Width,
                Height = Height,
                MipLevels = 1,
                ArraySize = 1,
                Format = ColorFormat,
                SampleDesc = new SampleDescription { Count = 1 },
                Usage = Usage.Staging,
                CpuAccessFlags = CpuAccessFlags.Read,
            };
            if (!HResult.Check(Device.CreateTexture2D(description, out _readback), "CreateTexture2D(read back)") || _readback == null)
            {
                return null;
            }
        }

        Context.CopyResource(_readback, _colorTexture);
        byte[] pixels = new byte[Width * Height * 4];
        if (!HResult.Check(Context.Read(_readback, 0, (int)Width * 4, (int)Height, pixels), "Map(read back)"))
        {
            return null;
        }
        for (int pixel = 3; pixel < pixels.Length; pixel += 4)
        {
            pixels[pixel] = 0xFF;
        }
        return pixels;
    }

    public static Vector4 ColorOf(uint color) => new(((color >> 16) & 0xFF) / 255f, ((color >> 8) & 0xFF) / 255f, (color & 0xFF) / 255f, (color >> 24) / 255f);

    public void Dispose()
    {
        DestroyTargets();
        for (int index = 0; index < _clearDepthStencil.Length; index++)
        {
            Release(ref _clearDepthStencil[index]);
        }
        Release(ref _noColorWrites);
        Release(ref _noDepth);
        Release(ref _screenRasterizer);
        Release(ref _clearValues);
        Release(ref _linearSampler);
        Release(ref _pointSampler);
        Release(ref _gammaView);
        Release(ref _gammaTexture);
        Release(ref _clearPixelShader);
        Release(ref _presentPixelShader);
        Release(ref _screenVertexShader);
        Release(ref _factory);
        Context.Dispose();
        Device.Dispose();
    }
}
