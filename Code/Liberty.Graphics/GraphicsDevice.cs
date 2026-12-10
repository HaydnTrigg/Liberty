using System;
using System.Collections.Generic;
using System.Drawing;
using Liberty.Graphics.Interop;
using Liberty.Graphics.Shaders;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Graphics;

internal readonly record struct OutputMode(uint Width, uint Height, uint RefreshRate);

internal sealed unsafe class GraphicsDevice : IDisposable
{
    private const DxgiFormat ColorFormat = DxgiFormat.B8G8R8A8Unorm;
    private const DxgiFormat DepthFormat = DxgiFormat.D24UnormS8Uint;

    private ComPtr<ID3D11Device> device;
    private ComPtr<ID3D11DeviceContext> context;
    private ComPtr<IDXGIFactory2> factory;

    private ComPtr<IDXGISwapChain1> swapChain;
    private ComPtr<ID3D11RenderTargetView> backBufferTarget;
    private nint window;
    private uint swapWidth;
    private uint swapHeight;

    private ComPtr<ID3D11Texture2D> colorTexture;
    private ComPtr<ID3D11RenderTargetView> colorTarget;
    private ComPtr<ID3D11ShaderResourceView> colorView;
    private ComPtr<ID3D11Texture2D> depthTexture;
    private ComPtr<ID3D11DepthStencilView> depthView;
    private ComPtr<ID3D11Texture2D> readback;

    private ComPtr<ID3D11VertexShader> screenVertexShader;
    private ComPtr<ID3D11PixelShader> presentPixelShader;
    private ComPtr<ID3D11PixelShader> clearPixelShader;
    private ComPtr<ID3D11Texture2D> gammaTexture;
    private ComPtr<ID3D11ShaderResourceView> gammaView;
    private ComPtr<ID3D11SamplerState> pointSampler;
    private ComPtr<ID3D11SamplerState> linearSampler;
    private ComPtr<ID3D11Buffer> clearValues;
    private ComPtr<ID3D11RasterizerState> screenRasterizer;
    private ComPtr<ID3D11DepthStencilState> noDepth;
    private ComPtr<ID3D11BlendState> noColorWrites;
    private readonly ComPtr<ID3D11DepthStencilState>[] clearDepthStencil = new ComPtr<ID3D11DepthStencilState>[4];

    private static readonly DepthStencilOperationDescription KeepStencil = new()
    {
        StencilFailOperation = 1,
        StencilDepthFailOperation = 1,
        StencilPassOperation = 1,
        StencilFunction = 8,
    };

    private GraphicsDevice()
    {
    }

    public ID3D11Device* Device => device.Pointer;

    public ID3D11DeviceContext* Context => context.Pointer;

    public int FeatureLevel { get; private set; }

    public uint MaxTextureSize => FeatureLevel >= Direct3D11.FeatureLevel11_0 ? 16384u : 8192u;

    public List<OutputMode> Modes { get; } = [];

    public uint Width { get; private set; }

    public uint Height { get; private set; }

    public ID3D11RenderTargetView* ColorTarget => colorTarget.Pointer;

    public ID3D11DepthStencilView* DepthTarget => depthView.Pointer;

    public static GraphicsDevice? Create(bool debug)
    {
        GraphicsDevice graphics = new();
        if (!graphics.CreateDevice(Direct3D11.DriverTypeHardware, debug) && !graphics.CreateDevice(Direct3D11.DriverTypeWarp, debug))
        {
            graphics.Dispose();
            return null;
        }
        if (!graphics.Initialize())
        {
            graphics.Dispose();
            return null;
        }
        return graphics;
    }

    public bool CanSample(DxgiFormat format)
    {
        uint support = 0;
        const uint needed = ID3D11Device.FormatSupportTexture2D | ID3D11Device.FormatSupportShaderSample;
        return device.Pointer->CheckFormatSupport(format, &support) >= 0 && (support & needed) == needed;
    }

    private bool CreateDevice(int driverType, bool debug)
    {
        int* levels = stackalloc int[] { Direct3D11.FeatureLevel11_0, Direct3D11.FeatureLevel10_1, Direct3D11.FeatureLevel10_0 };
        uint flags = Direct3D11.CreateDeviceBgraSupport | (debug ? Direct3D11.CreateDeviceDebug : 0);
        ID3D11Device* createdDevice = null;
        ID3D11DeviceContext* createdContext = null;
        int level = 0;
        int result = Direct3D11.D3D11CreateDevice(null, driverType, 0, flags, levels, 3, Direct3D11.SdkVersion, &createdDevice, &level, &createdContext);
        if (result < 0 && debug)
        {
            Log.Warning($"Direct3D 11's debug layer is not available (0x{result:X8})");
            flags &= ~Direct3D11.CreateDeviceDebug;
            result = Direct3D11.D3D11CreateDevice(null, driverType, 0, flags, levels, 3, Direct3D11.SdkVersion, &createdDevice, &level, &createdContext);
        }
        if (!HResult.Check(result, $"D3D11CreateDevice (driver type {driverType})"))
        {
            return false;
        }
        device = new ComPtr<ID3D11Device>(createdDevice);
        context = new ComPtr<ID3D11DeviceContext>(createdContext);
        FeatureLevel = level;
        Log.Notice($"Liberty.Graphics: Direct3D 11 device, feature level {level >> 12}_{(level >> 8) & 0xF}{(driverType == Direct3D11.DriverTypeWarp ? " (WARP)" : "")}");
        return true;
    }

    private bool Initialize()
    {
        using ComPtr<IDXGIDevice> dxgiDevice = device.QueryInterface<IDXGIDevice>();
        IDXGIAdapter* adapter = null;
        if (dxgiDevice.IsNull || !HResult.Check(dxgiDevice.Pointer->GetAdapter(&adapter), "IDXGIDevice.GetAdapter"))
        {
            return false;
        }
        using ComPtr<IDXGIAdapter> adapterPointer = new(adapter);
        Guid factoryIid = IDXGIFactory2.Iid;
        void* createdFactory = null;
        if (!HResult.Check(adapter->GetParent(&factoryIid, &createdFactory), "IDXGIAdapter.GetParent(IDXGIFactory2)"))
        {
            return false;
        }
        factory = new ComPtr<IDXGIFactory2>((IDXGIFactory2*)createdFactory);
        ReadModes(adapter);

        byte[] vertexCode = ShaderCode.Load("Screen", "ScreenVertexMain");
        byte[] presentCode = ShaderCode.Load("Screen", "PresentPixelMain");
        byte[] clearCode = ShaderCode.Load("Screen", "ClearPixelMain");
        ID3D11VertexShader* vertexShader = null;
        ID3D11PixelShader* presentShader = null;
        ID3D11PixelShader* clearShader = null;
        fixed (byte* code = vertexCode)
        {
            HResult.Check(device.Pointer->CreateVertexShader(code, (nuint)vertexCode.Length, null, &vertexShader), "CreateVertexShader(Screen)");
        }
        fixed (byte* code = presentCode)
        {
            HResult.Check(device.Pointer->CreatePixelShader(code, (nuint)presentCode.Length, null, &presentShader), "CreatePixelShader(Present)");
        }
        fixed (byte* code = clearCode)
        {
            HResult.Check(device.Pointer->CreatePixelShader(code, (nuint)clearCode.Length, null, &clearShader), "CreatePixelShader(Clear)");
        }
        screenVertexShader = new(vertexShader);
        presentPixelShader = new(presentShader);
        clearPixelShader = new(clearShader);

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
        ID3D11Texture2D* ramp = null;
        HResult.Check(device.Pointer->CreateTexture2D(&rampDescription, null, &ramp), "CreateTexture2D(gamma ramp)");
        gammaTexture = new(ramp);
        ID3D11ShaderResourceView* rampView = null;
        HResult.Check(device.Pointer->CreateShaderResourceView(ramp, null, &rampView), "CreateShaderResourceView(gamma ramp)");
        gammaView = new(rampView);

        pointSampler = CreateSampler(0x0);
        linearSampler = CreateSampler(0x15);

        BufferDescription valuesDescription = new() { ByteWidth = 32, Usage = Usage.Default, BindFlags = BindFlags.ConstantBuffer };
        ID3D11Buffer* values = null;
        HResult.Check(device.Pointer->CreateBuffer(&valuesDescription, null, &values), "CreateBuffer(clear values)");
        clearValues = new(values);

        RasterizerDescription rasterizer = new() { FillMode = 3, CullMode = 1, DepthClipEnable = 1 };
        ID3D11RasterizerState* rasterizerState = null;
        HResult.Check(device.Pointer->CreateRasterizerState(&rasterizer, &rasterizerState), "CreateRasterizerState(screen)");
        screenRasterizer = new(rasterizerState);

        DepthStencilDescription depth = new() { DepthFunction = 8, FrontFace = KeepStencil, BackFace = KeepStencil };
        ID3D11DepthStencilState* depthState = null;
        HResult.Check(device.Pointer->CreateDepthStencilState(&depth, &depthState), "CreateDepthStencilState(none)");
        noDepth = new(depthState);

        BlendDescription blend = new();
        blend.RenderTarget[0].SourceBlend = 2;
        blend.RenderTarget[0].DestinationBlend = 1;
        blend.RenderTarget[0].BlendOperation = 1;
        blend.RenderTarget[0].SourceBlendAlpha = 2;
        blend.RenderTarget[0].DestinationBlendAlpha = 1;
        blend.RenderTarget[0].BlendOperationAlpha = 1;
        ID3D11BlendState* blendState = null;
        HResult.Check(device.Pointer->CreateBlendState(&blend, &blendState), "CreateBlendState(no colour)");
        noColorWrites = new(blendState);

        SetGammaRamp(null);
        return !screenVertexShader.IsNull && !presentPixelShader.IsNull && !clearPixelShader.IsNull && !gammaView.IsNull;
    }

    private ComPtr<ID3D11SamplerState> CreateSampler(uint filter)
    {
        SamplerDescription description = new() { Filter = filter, AddressU = 3, AddressV = 3, AddressW = 3, ComparisonFunction = 1, MaxLod = float.MaxValue };
        ID3D11SamplerState* sampler = null;
        HResult.Check(device.Pointer->CreateSamplerState(&description, &sampler), "CreateSamplerState(screen)");
        return new(sampler);
    }

    private void ReadModes(IDXGIAdapter* adapter)
    {
        IDXGIOutput* output = null;
        if (adapter->EnumOutputs(0, &output) < 0)
        {
            return;
        }
        using ComPtr<IDXGIOutput> outputPointer = new(output);
        uint count = 0;
        if (output->GetDisplayModeList(ColorFormat, 0, &count, null) < 0 || count == 0)
        {
            return;
        }
        ModeDescription[] modes = new ModeDescription[count];
        fixed (ModeDescription* list = modes)
        {
            if (output->GetDisplayModeList(ColorFormat, 0, &count, list) < 0)
            {
                return;
            }
        }
        for (int index = 0; index < count; index++)
        {
            ModeDescription mode = modes[index];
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
        ID3D11Texture2D* color = null;
        if (!HResult.Check(device.Pointer->CreateTexture2D(&colorDescription, null, &color), $"CreateTexture2D(render target {width} x {height})"))
        {
            DestroyTargets();
            return false;
        }
        colorTexture = new(color);
        ID3D11RenderTargetView* target = null;
        ID3D11ShaderResourceView* view = null;
        HResult.Check(device.Pointer->CreateRenderTargetView(color, null, &target), "CreateRenderTargetView");
        HResult.Check(device.Pointer->CreateShaderResourceView(color, null, &view), "CreateShaderResourceView(render target)");
        colorTarget = new(target);
        colorView = new(view);

        Texture2DDescription depthDescription = colorDescription with { Format = DepthFormat, BindFlags = BindFlags.DepthStencil };
        ID3D11Texture2D* depth = null;
        if (!HResult.Check(device.Pointer->CreateTexture2D(&depthDescription, null, &depth), "CreateTexture2D(depth)"))
        {
            DestroyTargets();
            return false;
        }
        depthTexture = new(depth);
        ID3D11DepthStencilView* depthStencil = null;
        HResult.Check(device.Pointer->CreateDepthStencilView(depth, null, &depthStencil), "CreateDepthStencilView");
        depthView = new(depthStencil);

        if (targetWindow != 0 && !CreateSwapChain(targetWindow))
        {
            DestroyTargets();
            return false;
        }
        BindTargets();
        return !colorTarget.IsNull && !colorView.IsNull && !depthView.IsNull;
    }

    private bool CreateSwapChain(nint targetWindow)
    {
        window = targetWindow;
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
        IDXGISwapChain1* created = null;
        if (!HResult.Check(factory.Pointer->CreateSwapChainForHwnd(device.Pointer, targetWindow, &description, null, null, &created), "CreateSwapChainForHwnd"))
        {
            return false;
        }
        swapChain = new(created);
        factory.Pointer->MakeWindowAssociation(targetWindow, IDXGIFactory2.NoWindowChanges | IDXGIFactory2.NoAltEnter);
        swapWidth = width;
        swapHeight = height;
        return CreateBackBufferTarget();
    }

    private bool CreateBackBufferTarget()
    {
        Guid iid = ID3D11Texture2D.Iid;
        void* buffer = null;
        if (!HResult.Check(swapChain.Pointer->GetBuffer(0, &iid, &buffer), "IDXGISwapChain.GetBuffer"))
        {
            return false;
        }
        using ComPtr<ID3D11Texture2D> backBuffer = new((ID3D11Texture2D*)buffer);
        ID3D11RenderTargetView* target = null;
        bool made = HResult.Check(device.Pointer->CreateRenderTargetView(buffer, null, &target), "CreateRenderTargetView(back buffer)");
        backBufferTarget = new(target);
        return made;
    }

    private (uint Width, uint Height) ClientSize()
    {
        Rect client;
        User32.GetClientRect(window, &client);
        return ((uint)Math.Max(1, client.Right), (uint)Math.Max(1, client.Bottom));
    }

    public void DestroyTargets()
    {
        if (!context.IsNull)
        {
            context.Pointer->ClearState();
            context.Pointer->Flush();
        }
        backBufferTarget.Dispose();
        swapChain.Dispose();
        colorView.Dispose();
        colorTarget.Dispose();
        colorTexture.Dispose();
        depthView.Dispose();
        depthTexture.Dispose();
        readback.Dispose();
        window = 0;
        Width = 0;
        Height = 0;
    }

    public void BindTargets()
    {
        ID3D11RenderTargetView* target = colorTarget.Pointer;
        context.Pointer->OMSetRenderTargets(1, &target, depthView.Pointer);
    }

    public void ClearWhole(ClearFlags flags, uint color, float depth, byte stencil)
    {
        if ((flags & ClearFlags.Color) != 0)
        {
            float* values = stackalloc float[4];
            ColorToFloats(color, values);
            context.Pointer->ClearRenderTargetView(colorTarget.Pointer, values);
        }
        uint depthFlags = ((flags & ClearFlags.Depth) != 0 ? ID3D11DeviceContext.ClearDepth : 0) |
            ((flags & ClearFlags.Stencil) != 0 ? ID3D11DeviceContext.ClearStencil : 0);
        if (depthFlags != 0)
        {
            context.Pointer->ClearDepthStencilView(depthView.Pointer, depthFlags, depth, stencil);
        }
    }

    public void ClearArea(PixelRectangle area, ClearFlags flags, uint color, float depth, byte stencil)
    {
        float* values = stackalloc float[8];
        ColorToFloats(color, values);
        values[4] = depth;
        context.Pointer->UpdateSubresource(clearValues.Pointer, 0, null, values, 0, 0);

        int stateIndex = ((flags & ClearFlags.Depth) != 0 ? 1 : 0) | ((flags & ClearFlags.Stencil) != 0 ? 2 : 0);
        if (clearDepthStencil[stateIndex].IsNull)
        {
            DepthStencilDescription description = new()
            {
                DepthEnable = (flags & ClearFlags.Depth) != 0 ? 1 : 0,
                DepthWriteMask = 1,
                DepthFunction = 8,
                StencilEnable = (flags & ClearFlags.Stencil) != 0 ? 1 : 0,
                StencilReadMask = 0xFF,
                StencilWriteMask = 0xFF,
                FrontFace = new DepthStencilOperationDescription { StencilFailOperation = 3, StencilDepthFailOperation = 3, StencilPassOperation = 3, StencilFunction = 8 },
                BackFace = new DepthStencilOperationDescription { StencilFailOperation = 3, StencilDepthFailOperation = 3, StencilPassOperation = 3, StencilFunction = 8 },
            };
            ID3D11DepthStencilState* state = null;
            HResult.Check(device.Pointer->CreateDepthStencilState(&description, &state), "CreateDepthStencilState(clear)");
            clearDepthStencil[stateIndex] = new(state);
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
        ID3D11Buffer* buffer = clearValues.Pointer;
        ID3D11DeviceContext* immediate = context.Pointer;
        immediate->RSSetViewports(1, &viewport);
        immediate->RSSetState(screenRasterizer.Pointer);
        immediate->OMSetBlendState((flags & ClearFlags.Color) != 0 ? null : noColorWrites.Pointer, null, 0xFFFFFFFF);
        immediate->OMSetDepthStencilState(clearDepthStencil[stateIndex].Pointer, stencil);
        immediate->IASetInputLayout(null);
        immediate->IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        immediate->VSSetShader(screenVertexShader.Pointer, null, 0);
        immediate->PSSetShader(clearPixelShader.Pointer, null, 0);
        immediate->PSSetConstantBuffers(0, 1, &buffer);
        immediate->Draw(3, 0);
    }

    public void SetGammaRamp(ushort[]? ramp)
    {
        ushort* texels = stackalloc ushort[256 * 4];
        for (int entry = 0; entry < 256; entry++)
        {
            for (int channel = 0; channel < 3; channel++)
            {
                texels[entry * 4 + channel] = ramp != null ? ramp[channel * 256 + entry] : (ushort)(entry * 257);
            }
            texels[entry * 4 + 3] = 0xFFFF;
        }
        context.Pointer->UpdateSubresource(gammaTexture.Pointer, 0, null, texels, 256 * 8, 0);
    }

    public int Present(uint syncInterval)
    {
        if (swapChain.IsNull)
        {
            return HResult.Ok;
        }

        (uint width, uint height) = ClientSize();
        if (width != swapWidth || height != swapHeight)
        {
            context.Pointer->OMSetRenderTargets(0, null, null);
            backBufferTarget.Dispose();
            if (!HResult.Check(swapChain.Pointer->ResizeBuffers(0, width, height, DxgiFormat.Unknown, 0), "IDXGISwapChain.ResizeBuffers") ||
                !CreateBackBufferTarget())
            {
                return unchecked((int)0x80004005);
            }
            swapWidth = width;
            swapHeight = height;
        }

        ID3D11DeviceContext* immediate = context.Pointer;
        ID3D11RenderTargetView* target = backBufferTarget.Pointer;
        immediate->OMSetRenderTargets(1, &target, null);
        float* black = stackalloc float[4] { 0, 0, 0, 1 };
        immediate->ClearRenderTargetView(target, black);

        Rectangle area = RenderRectangle(width, height);
        Viewport viewport = new() { TopLeftX = area.X, TopLeftY = area.Y, Width = area.Width, Height = area.Height, MinDepth = 0, MaxDepth = 1 };
        ID3D11ShaderResourceView** views = stackalloc ID3D11ShaderResourceView*[2] { colorView.Pointer, gammaView.Pointer };
        ID3D11SamplerState* sampler = area.Width == Width && area.Height == Height ? pointSampler.Pointer : linearSampler.Pointer;
        immediate->RSSetViewports(1, &viewport);
        immediate->RSSetState(screenRasterizer.Pointer);
        immediate->OMSetBlendState(null, null, 0xFFFFFFFF);
        immediate->OMSetDepthStencilState(noDepth.Pointer, 0);
        immediate->IASetInputLayout(null);
        immediate->IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        immediate->VSSetShader(screenVertexShader.Pointer, null, 0);
        immediate->PSSetShader(presentPixelShader.Pointer, null, 0);
        immediate->PSSetShaderResources(0, 2, views);
        immediate->PSSetSamplers(0, 1, &sampler);
        immediate->Draw(3, 0);

        ID3D11ShaderResourceView** none = stackalloc ID3D11ShaderResourceView*[2];
        immediate->PSSetShaderResources(0, 2, none);
        int result = swapChain.Pointer->Present(syncInterval, 0);
        BindTargets();
        return result;
    }

    private Rectangle RenderRectangle(uint clientWidth, uint clientHeight)
    {
        GameWindow? game = GameWindow.Main;
        if (game != null && game.Handle == window)
        {
            return game.RenderRectangle;
        }
        return new Rectangle(0, 0, (int)clientWidth, (int)clientHeight);
    }

    public byte[]? ReadFrame()
    {
        if (colorTexture.IsNull)
        {
            return null;
        }
        if (readback.IsNull)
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
            ID3D11Texture2D* staging = null;
            if (!HResult.Check(device.Pointer->CreateTexture2D(&description, null, &staging), "CreateTexture2D(read back)"))
            {
                return null;
            }
            readback = new(staging);
        }

        context.Pointer->CopyResource(readback.Pointer, colorTexture.Pointer);
        MappedSubresource mapped;
        if (!HResult.Check(context.Pointer->Map(readback.Pointer, 0, MapType.Read, 0, &mapped), "Map(read back)"))
        {
            return null;
        }
        byte[] pixels = new byte[Width * Height * 4];
        fixed (byte* destination = pixels)
        {
            for (uint row = 0; row < Height; row++)
            {
                uint* source = (uint*)((byte*)mapped.Data + row * mapped.RowPitch);
                uint* line = (uint*)(destination + row * Width * 4);
                for (uint column = 0; column < Width; column++)
                {
                    line[column] = source[column] | 0xFF000000;
                }
            }
        }
        context.Pointer->Unmap(readback.Pointer, 0);
        return pixels;
    }

    public static void ColorToFloats(uint color, float* values)
    {
        values[0] = ((color >> 16) & 0xFF) / 255f;
        values[1] = ((color >> 8) & 0xFF) / 255f;
        values[2] = (color & 0xFF) / 255f;
        values[3] = (color >> 24) / 255f;
    }

    public void Dispose()
    {
        DestroyTargets();
        foreach (ref ComPtr<ID3D11DepthStencilState> state in clearDepthStencil.AsSpan())
        {
            state.Dispose();
        }
        noColorWrites.Dispose();
        noDepth.Dispose();
        screenRasterizer.Dispose();
        clearValues.Dispose();
        linearSampler.Dispose();
        pointSampler.Dispose();
        gammaView.Dispose();
        gammaTexture.Dispose();
        clearPixelShader.Dispose();
        presentPixelShader.Dispose();
        screenVertexShader.Dispose();
        factory.Dispose();
        context.Dispose();
        device.Dispose();
    }
}
