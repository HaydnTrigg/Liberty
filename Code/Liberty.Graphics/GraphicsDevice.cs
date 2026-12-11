using System;
using System.Collections.Generic;
using System.Drawing;
using Liberty.Graphics.Interop;
using Liberty.Graphics.Shaders;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Graphics;

internal readonly record struct OutputMode(uint Width, uint Height, uint RefreshRate);

internal sealed class GraphicsDevice : IDisposable
{
    private const DxgiFormat ColorFormat = DxgiFormat.B8G8R8A8Unorm;
    private const DxgiFormat DepthFormat = DxgiFormat.D24UnormS8Uint;

    private ID3D11Device? device;
    private ID3D11DeviceContext? context;
    private IDXGIFactory2? factory;

    private IDXGISwapChain1? swapChain;
    private ID3D11RenderTargetView? backBufferTarget;
    private nint window;
    private uint swapWidth;
    private uint swapHeight;

    private ID3D11Texture2D? colorTexture;
    private ID3D11RenderTargetView? colorTarget;
    private ID3D11ShaderResourceView? colorView;
    private ID3D11Texture2D? depthTexture;
    private ID3D11DepthStencilView? depthView;
    private ID3D11Texture2D? readback;

    private ID3D11VertexShader? screenVertexShader;
    private ID3D11PixelShader? presentPixelShader;
    private ID3D11PixelShader? clearPixelShader;
    private ID3D11Texture2D? gammaTexture;
    private ID3D11ShaderResourceView? gammaView;
    private ID3D11SamplerState? pointSampler;
    private ID3D11SamplerState? linearSampler;
    private ID3D11Buffer? clearValues;
    private ID3D11RasterizerState? screenRasterizer;
    private ID3D11DepthStencilState? noDepth;
    private ID3D11BlendState? noColorWrites;
    private readonly ID3D11DepthStencilState?[] clearDepthStencil = new ID3D11DepthStencilState?[4];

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

    public ID3D11Device Device => device!;

    public ID3D11DeviceContext Context => context!;

    public int FeatureLevel { get; private set; }

    public uint MaxTextureSize => FeatureLevel >= Direct3D11.FeatureLevel11_0 ? 16384u : 8192u;

    public List<OutputMode> Modes { get; } = [];

    public uint Width { get; private set; }

    public uint Height { get; private set; }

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
        const uint needed = ID3D11Device.FormatSupportTexture2D | ID3D11Device.FormatSupportShaderSample;
        return Device.CheckFormatSupport(format, out uint support) >= 0 && (support & needed) == needed;
    }

    private bool CreateDevice(int driverType, bool debug)
    {
        ReadOnlySpan<int> levels = [Direct3D11.FeatureLevel11_0, Direct3D11.FeatureLevel10_1, Direct3D11.FeatureLevel10_0];
        uint flags = Direct3D11.CreateDeviceBgraSupport | (debug ? Direct3D11.CreateDeviceDebug : 0);
        int result = Direct3D11.CreateDevice(driverType, flags, levels, out ID3D11Device? createdDevice, out int level, out ID3D11DeviceContext? createdContext);
        if (result < 0 && debug)
        {
            Log.Warning($"Direct3D 11's debug layer is not available (0x{result:X8})");
            flags &= ~Direct3D11.CreateDeviceDebug;
            result = Direct3D11.CreateDevice(driverType, flags, levels, out createdDevice, out level, out createdContext);
        }
        if (!HResult.Check(result, $"D3D11CreateDevice (driver type {driverType})"))
        {
            return false;
        }
        device = createdDevice;
        context = createdContext;
        FeatureLevel = level;
        Log.Notice($"Liberty.Graphics: Direct3D 11 device, feature level {level >> 12}_{(level >> 8) & 0xF}{(driverType == Direct3D11.DriverTypeWarp ? " (WARP)" : "")}");
        return true;
    }

    private bool Initialize()
    {
        using IDXGIDevice? dxgiDevice = Device.QueryInterface<IDXGIDevice>();
        IDXGIAdapter? adapter = null;
        if (dxgiDevice == null || !HResult.Check(dxgiDevice.GetAdapter(out adapter), "IDXGIDevice.GetAdapter"))
        {
            adapter?.Dispose();
            return false;
        }
        using IDXGIAdapter ownedAdapter = adapter!;
        if (!HResult.Check(ownedAdapter.GetParent(out factory), "IDXGIAdapter.GetParent(IDXGIFactory2)"))
        {
            return false;
        }
        ReadModes(ownedAdapter);

        HResult.Check(Device.CreateVertexShader(ShaderCode.Load("Screen", "ScreenVertexMain"), out screenVertexShader), "CreateVertexShader(Screen)");
        HResult.Check(Device.CreatePixelShader(ShaderCode.Load("Screen", "PresentPixelMain"), out presentPixelShader), "CreatePixelShader(Present)");
        HResult.Check(Device.CreatePixelShader(ShaderCode.Load("Screen", "ClearPixelMain"), out clearPixelShader), "CreatePixelShader(Clear)");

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
        HResult.Check(Device.CreateTexture2D(rampDescription, out gammaTexture), "CreateTexture2D(gamma ramp)");
        if (gammaTexture != null)
        {
            HResult.Check(Device.CreateShaderResourceView(gammaTexture, out gammaView), "CreateShaderResourceView(gamma ramp)");
        }

        pointSampler = CreateSampler(0x0);
        linearSampler = CreateSampler(0x15);

        BufferDescription valuesDescription = new() { ByteWidth = 32, Usage = Usage.Default, BindFlags = BindFlags.ConstantBuffer };
        HResult.Check(Device.CreateBuffer(valuesDescription, out clearValues), "CreateBuffer(clear values)");

        RasterizerDescription rasterizer = new() { FillMode = 3, CullMode = 1, DepthClipEnable = 1 };
        HResult.Check(Device.CreateRasterizerState(rasterizer, out screenRasterizer), "CreateRasterizerState(screen)");

        DepthStencilDescription depth = new() { DepthFunction = 8, FrontFace = KeepStencil, BackFace = KeepStencil };
        HResult.Check(Device.CreateDepthStencilState(depth, out noDepth), "CreateDepthStencilState(none)");

        BlendDescription blend = new();
        blend.RenderTarget[0].SourceBlend = 2;
        blend.RenderTarget[0].DestinationBlend = 1;
        blend.RenderTarget[0].BlendOperation = 1;
        blend.RenderTarget[0].SourceBlendAlpha = 2;
        blend.RenderTarget[0].DestinationBlendAlpha = 1;
        blend.RenderTarget[0].BlendOperationAlpha = 1;
        HResult.Check(Device.CreateBlendState(blend, out noColorWrites), "CreateBlendState(no colour)");

        SetGammaRamp(null);
        return screenVertexShader != null && presentPixelShader != null && clearPixelShader != null && gammaView != null;
    }

    private ID3D11SamplerState? CreateSampler(uint filter)
    {
        SamplerDescription description = new() { Filter = filter, AddressU = 3, AddressV = 3, AddressW = 3, ComparisonFunction = 1, MaxLod = float.MaxValue };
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
        if (!HResult.Check(Device.CreateTexture2D(colorDescription, out colorTexture), $"CreateTexture2D(render target {width} x {height})"))
        {
            DestroyTargets();
            return false;
        }
        HResult.Check(Device.CreateRenderTargetView(colorTexture!, out colorTarget), "CreateRenderTargetView");
        HResult.Check(Device.CreateShaderResourceView(colorTexture!, out colorView), "CreateShaderResourceView(render target)");

        Texture2DDescription depthDescription = colorDescription with { Format = DepthFormat, BindFlags = BindFlags.DepthStencil };
        if (!HResult.Check(Device.CreateTexture2D(depthDescription, out depthTexture), "CreateTexture2D(depth)"))
        {
            DestroyTargets();
            return false;
        }
        HResult.Check(Device.CreateDepthStencilView(depthTexture!, out depthView), "CreateDepthStencilView");

        if (targetWindow != 0 && !CreateSwapChain(targetWindow))
        {
            DestroyTargets();
            return false;
        }
        BindTargets();
        return colorTarget != null && colorView != null && depthView != null;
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
        if (!HResult.Check(factory!.CreateSwapChainForHwnd(Device, targetWindow, description, out swapChain), "CreateSwapChainForHwnd"))
        {
            return false;
        }
        factory.MakeWindowAssociation(targetWindow, IDXGIFactory2.NoWindowChanges | IDXGIFactory2.NoAltEnter);
        swapWidth = width;
        swapHeight = height;
        return CreateBackBufferTarget();
    }

    private bool CreateBackBufferTarget()
    {
        if (!HResult.Check(swapChain!.GetBuffer(0, out ID3D11Texture2D? buffer), "IDXGISwapChain.GetBuffer"))
        {
            buffer?.Dispose();
            return false;
        }
        using ID3D11Texture2D backBuffer = buffer!;
        return HResult.Check(Device.CreateRenderTargetView(backBuffer, out backBufferTarget), "CreateRenderTargetView(back buffer)");
    }

    private (uint Width, uint Height) ClientSize()
    {
        User32.GetClientRect(window, out Rect client);
        return ((uint)Math.Max(1, client.Right), (uint)Math.Max(1, client.Bottom));
    }

    public void DestroyTargets()
    {
        if (context != null)
        {
            context.ClearState();
            context.Flush();
        }
        Release(ref backBufferTarget);
        Release(ref swapChain);
        Release(ref colorView);
        Release(ref colorTarget);
        Release(ref colorTexture);
        Release(ref depthView);
        Release(ref depthTexture);
        Release(ref readback);
        window = 0;
        Width = 0;
        Height = 0;
    }

    private static void Release<T>(ref T? reference) where T : ComObject
    {
        reference?.Dispose();
        reference = null;
    }

    public void BindTargets() => Context.OMSetRenderTargets([colorTarget], depthView);

    public void ClearWhole(ClearFlags flags, uint color, float depth, byte stencil)
    {
        if ((flags & ClearFlags.Color) != 0)
        {
            Context.ClearRenderTargetView(colorTarget, ColorToFloats(color));
        }
        uint depthFlags = ((flags & ClearFlags.Depth) != 0 ? ID3D11DeviceContext.ClearDepth : 0) |
            ((flags & ClearFlags.Stencil) != 0 ? ID3D11DeviceContext.ClearStencil : 0);
        if (depthFlags != 0)
        {
            Context.ClearDepthStencilView(depthView, depthFlags, depth, stencil);
        }
    }

    public void ClearArea(PixelRectangle area, ClearFlags flags, uint color, float depth, byte stencil)
    {
        float[] values = new float[8];
        ColorToFloats(color).CopyTo(values, 0);
        values[4] = depth;
        Context.UpdateSubresource<float>(clearValues!, 0, values, 0);

        int stateIndex = ((flags & ClearFlags.Depth) != 0 ? 1 : 0) | ((flags & ClearFlags.Stencil) != 0 ? 2 : 0);
        if (clearDepthStencil[stateIndex] == null)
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
            HResult.Check(Device.CreateDepthStencilState(description, out clearDepthStencil[stateIndex]), "CreateDepthStencilState(clear)");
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
        immediate.RSSetState(screenRasterizer);
        immediate.OMSetBlendState((flags & ClearFlags.Color) != 0 ? null : noColorWrites, 0xFFFFFFFF);
        immediate.OMSetDepthStencilState(clearDepthStencil[stateIndex], stencil);
        immediate.IASetInputLayout(null);
        immediate.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        immediate.VSSetShader(screenVertexShader);
        immediate.PSSetShader(clearPixelShader);
        immediate.PSSetConstantBuffers(0, [clearValues]);
        immediate.Draw(3, 0);
    }

    public void SetGammaRamp(ushort[]? ramp)
    {
        if (gammaTexture == null)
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
        Context.UpdateSubresource<ushort>(gammaTexture, 0, texels, 256 * 8);
    }

    public int Present(uint syncInterval)
    {
        if (swapChain == null)
        {
            return HResult.Ok;
        }

        (uint width, uint height) = ClientSize();
        if (width != swapWidth || height != swapHeight)
        {
            Context.OMSetRenderTargets([], null);
            Release(ref backBufferTarget);
            if (!HResult.Check(swapChain.ResizeBuffers(0, width, height, DxgiFormat.Unknown, 0), "IDXGISwapChain.ResizeBuffers") ||
                !CreateBackBufferTarget())
            {
                return unchecked((int)0x80004005);
            }
            swapWidth = width;
            swapHeight = height;
        }

        ID3D11DeviceContext immediate = Context;
        immediate.OMSetRenderTargets([backBufferTarget], null);
        immediate.ClearRenderTargetView(backBufferTarget, [0, 0, 0, 1]);

        Rectangle area = RenderRectangle(width, height);
        Viewport viewport = new() { TopLeftX = area.X, TopLeftY = area.Y, Width = area.Width, Height = area.Height, MinDepth = 0, MaxDepth = 1 };
        ID3D11SamplerState? sampler = area.Width == Width && area.Height == Height ? pointSampler : linearSampler;
        immediate.RSSetViewport(viewport);
        immediate.RSSetState(screenRasterizer);
        immediate.OMSetBlendState(null, 0xFFFFFFFF);
        immediate.OMSetDepthStencilState(noDepth, 0);
        immediate.IASetInputLayout(null);
        immediate.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        immediate.VSSetShader(screenVertexShader);
        immediate.PSSetShader(presentPixelShader);
        immediate.PSSetShaderResources(0, [colorView, gammaView]);
        immediate.PSSetSamplers(0, [sampler]);
        immediate.Draw(3, 0);

        immediate.PSSetShaderResources(0, [null, null]);
        int result = swapChain.Present(syncInterval, 0);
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
        if (colorTexture == null)
        {
            return null;
        }
        if (readback == null)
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
            if (!HResult.Check(Device.CreateTexture2D(description, out readback), "CreateTexture2D(read back)"))
            {
                return null;
            }
        }

        Context.CopyResource(readback!, colorTexture);
        byte[] pixels = new byte[Width * Height * 4];
        if (!HResult.Check(Context.Read(readback!, 0, (int)Width * 4, (int)Height, pixels), "Map(read back)"))
        {
            return null;
        }
        for (int pixel = 3; pixel < pixels.Length; pixel += 4)
        {
            pixels[pixel] = 0xFF;
        }
        return pixels;
    }

    public static float[] ColorToFloats(uint color) =>
        [((color >> 16) & 0xFF) / 255f, ((color >> 8) & 0xFF) / 255f, (color & 0xFF) / 255f, (color >> 24) / 255f];

    public void Dispose()
    {
        DestroyTargets();
        for (int index = 0; index < clearDepthStencil.Length; index++)
        {
            Release(ref clearDepthStencil[index]);
        }
        Release(ref noColorWrites);
        Release(ref noDepth);
        Release(ref screenRasterizer);
        Release(ref clearValues);
        Release(ref linearSampler);
        Release(ref pointSampler);
        Release(ref gammaView);
        Release(ref gammaTexture);
        Release(ref clearPixelShader);
        Release(ref presentPixelShader);
        Release(ref screenVertexShader);
        Release(ref factory);
        Release(ref context);
        Release(ref device);
    }
}
