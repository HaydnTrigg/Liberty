using System;
using System.IO;
using Liberty.Files.Profile;
using Liberty.Graphics.Interop;
using Liberty.Platform;

namespace Liberty.Graphics;

public sealed unsafe partial class RenderPipeline : IDisposable
{
    public const int StageCount = 8;

    private const int RenderStateCount = 256;
    private const int StageStateCount = 32;
    private const uint BitsPerPixel32 = 32;

    private GraphicsDevice? device;
    private StateDefault[] renderStateDefaults = StateTables.RenderStates;
    private readonly uint[] pipelineStates = new uint[(int)PipelineState.Count];
    private readonly uint[] abilities = new uint[(int)DeviceAbility.Count];
    private readonly uint[] renderStates = new uint[RenderStateCount];
    private readonly uint[,] stageStates = new uint[StageCount, StageStateCount];
    private readonly ushort[] gammaRamp = new ushort[3 * 256];
    private BuffersInfo buffers;
    private bool buffersCreated;
    private bool inScene;
    private uint syncInterval;
    private Viewport viewport;
    private string? capturePath;

    public bool IsStarted => device != null;

    public GraphicsResult Startup(string? profileLines) => Startup(new ProfileSection(profileLines));

    public GraphicsResult Startup(ProfileSection? profile)
    {
        profile ??= new ProfileSection(null);
        Shutdown();
        device = GraphicsDevice.Create(GraphicsSettings.Debug);
        if (device == null)
        {
            Log.Warning("Liberty.Graphics: no Direct3D 11 device could be made");
            return GraphicsResult.Failed;
        }

        foreach (StateDefault state in StateTables.WithProfile(StateTables.PipelineStates, profile))
        {
            pipelineStates[state.State] = state.Value;
        }
        StateDefault[] abilityDefaults = StateTables.Abilities;
        foreach (StateDefault ability in abilityDefaults)
        {
            abilities[ability.State] = ability.Value;
        }
        abilities[(int)DeviceAbility.TextureMaxWidth] = device.MaxTextureSize;
        abilities[(int)DeviceAbility.TextureMaxHeight] = device.MaxTextureSize;
        foreach (StateDefault ability in abilityDefaults)
        {
            if (ability.Key.Length != 0 && profile.GetValue(ability.Key) != null)
            {
                abilities[ability.State] = profile.GetUnsigned(ability.Key, ability.Value);
            }
        }
        renderStateDefaults = StateTables.WithProfile(StateTables.RenderStates, profile);
        for (int entry = 0; entry < 256; entry++)
        {
            for (int channel = 0; channel < 3; channel++)
            {
                gammaRamp[channel * 256 + entry] = (ushort)(entry * 257);
            }
        }
        StartResources();
        return GraphicsResult.Ok;
    }

    public void Shutdown()
    {
        if (device == null)
        {
            return;
        }
        DestroyBuffers();
        StopResources();
        device.Dispose();
        device = null;
    }

    public void Dispose() => Shutdown();

    public GraphicsResult SetPipelineState(PipelineState state, uint value)
    {
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        if (state >= PipelineState.Count)
        {
            return GraphicsResult.Invalid;
        }
        pipelineStates[(int)state] = value;
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetPipelineState(PipelineState state, out uint value)
    {
        value = 0;
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        if (state >= PipelineState.Count)
        {
            return GraphicsResult.Invalid;
        }
        value = pipelineStates[(int)state];
        return GraphicsResult.Ok;
    }

    public GraphicsResult QueryAbility(DeviceAbility ability, out uint answer)
    {
        answer = 0;
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        if (ability >= DeviceAbility.Count)
        {
            return GraphicsResult.Invalid;
        }
        answer = abilities[(int)ability];
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetDisplayModeCount(out uint count)
    {
        count = device == null ? 0 : (uint)device.Modes.Count * 2;
        return device == null ? GraphicsResult.Failed : GraphicsResult.Ok;
    }

    public GraphicsResult GetDisplayMode(uint index, out DisplayMode mode)
    {
        mode = default;
        if (device == null || !TryGetMode(index, out mode))
        {
            return GraphicsResult.Failed;
        }
        uint badMode = abilities[(int)DeviceAbility.DeviceBadMode];
        return badMode != 0 && mode.Width >= badMode ? GraphicsResult.NotFound : GraphicsResult.Ok;
    }

    private bool TryGetMode(uint index, out DisplayMode mode)
    {
        mode = default;
        int count = device!.Modes.Count;
        if (index >= count * 2)
        {
            return false;
        }
        OutputMode output = device.Modes[(int)(index % count)];
        mode = new DisplayMode
        {
            Index = index,
            Width = output.Width,
            Height = output.Height,
            RefreshRate = output.RefreshRate,
            PixelFormat = index < count ? PixelFormat.X8R8G8B8 : PixelFormat.R5G6B5,
        };
        return true;
    }

    private static uint BitsOf(PixelFormat format) => format == PixelFormat.R5G6B5 ? 16 : BitsPerPixel32;

    public GraphicsResult CreateBuffers(nint window, in BuffersInfo requested, out BuffersInfo made)
    {
        made = default;
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        DestroyBuffers();

        uint adapter = uint.MaxValue;
        uint bits = BitsPerPixel32;
        if (requested.Fullscreen != 0)
        {
            adapter = requested.Adapter;
            if ((adapter & 0x80000000) != 0)
            {
                uint wantedBits = requested.Format == uint.MaxValue ? BitsPerPixel32 : requested.Format;
                if (!SelectMode(requested.Width, requested.Height, wantedBits, out adapter))
                {
                    Log.Warning($"Liberty.Graphics: create_buffers: no display mode {requested.Width} x {requested.Height} x {wantedBits}");
                    return GraphicsResult.Failed;
                }
            }
            if (!TryGetMode(adapter, out DisplayMode mode))
            {
                return GraphicsResult.Failed;
            }
            bits = BitsOf(mode.PixelFormat);
        }
        else if (requested.Format != uint.MaxValue)
        {
            if (requested.Format != 16 && requested.Format != 32)
            {
                return GraphicsResult.Failed;
            }
            bits = requested.Format;
        }

        uint depthBits = requested.DepthBits == uint.MaxValue ? bits : requested.DepthBits;
        if (!ChooseDepthFormat(ref depthBits, requested.StencilBits, out uint stencilBits))
        {
            return GraphicsResult.Failed;
        }

        if (requested.Width == 0 || requested.Height == 0 || !device.CreateTargets(window, requested.Width, requested.Height))
        {
            return GraphicsResult.Failed;
        }

        bool flip = requested.Flip != 0 && pipelineStates[(int)PipelineState.BrokenFlip] == 0;
        uint swapEffect = requested.PresentationInterval != 0 ? 4u : 3u;
        uint backBuffers = 1;
        if (requested.Fullscreen != 0 && flip)
        {
            backBuffers = requested.BufferCount - 1;
            swapEffect = 1;
        }
        else if (requested.Fullscreen == 0 && !flip)
        {
            swapEffect = 3;
        }
        syncInterval = requested.Fullscreen != 0 ? Math.Min(requested.PresentationInterval, 4u) : requested.PresentationInterval != 0 ? 1u : 0u;

        buffers = new BuffersInfo
        {
            Adapter = adapter,
            Width = requested.Width,
            Height = requested.Height,
            Format = bits,
            DepthBits = depthBits,
            StencilBits = stencilBits,
            PresentationInterval = requested.PresentationInterval,
            BufferCount = backBuffers + 1,
            Flip = (byte)(swapEffect & 1),
            Fullscreen = requested.Fullscreen,
        };
        made = buffers;
        buffersCreated = true;
        CreateBufferMemory();
        inScene = false;
        device.SetGammaRamp(buffers.Fullscreen != 0 ? gammaRamp : null);

        ResetRenderStates();
        ResetStageStates();
        viewport = new Viewport { Width = buffers.Width, Height = buffers.Height, MinDepth = 0, MaxDepth = 1 };
        ResetDrawState();
        return GraphicsResult.Ok;
    }

    private bool SelectMode(uint width, uint height, uint bits, out uint index)
    {
        uint badMode = abilities[(int)DeviceAbility.DeviceBadMode];
        for (index = 0; TryGetMode(index, out DisplayMode mode); index++)
        {
            if (mode.Width == width && mode.Height == height && BitsOf(mode.PixelFormat) == bits && (badMode == 0 || mode.Width < badMode))
            {
                return true;
            }
        }
        return false;
    }

    private static bool ChooseDepthFormat(ref uint depthBits, uint stencilBits, out uint madeStencilBits)
    {
        (uint Depth, uint Stencil)[] formats = [(16, 0), (24, 8), (24, 0)];
        int best = -1;
        long bestDepth = 100;
        long bestStencil = 100;
        for (int index = 0; index < formats.Length; index++)
        {
            long depthDelta = (long)depthBits - formats[index].Depth;
            long stencilDelta = (long)stencilBits - formats[index].Stencil;
            if (depthDelta < 0 || stencilDelta < 0 || (best >= 0 && stencilDelta > bestStencil))
            {
                continue;
            }
            if (best < 0 || stencilDelta < bestStencil || depthDelta < bestDepth)
            {
                best = index;
                bestDepth = depthDelta;
                bestStencil = stencilDelta;
            }
        }
        madeStencilBits = 0;
        if (best < 0)
        {
            return false;
        }
        depthBits = formats[best].Depth;
        madeStencilBits = formats[best].Stencil;
        return true;
    }

    public GraphicsResult DestroyBuffers()
    {
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        ReleaseBufferMemory();
        device.DestroyTargets();
        buffersCreated = false;
        inScene = false;
        return GraphicsResult.Ok;
    }

    public GraphicsResult Clear(ClearFlags flags, PixelRectangle? rectangle)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        PixelRectangle area = new()
        {
            Left = Math.Max(0, (int)viewport.TopLeftX),
            Top = Math.Max(0, (int)viewport.TopLeftY),
            Right = Math.Min((int)buffers.Width, (int)(viewport.TopLeftX + viewport.Width)),
            Bottom = Math.Min((int)buffers.Height, (int)(viewport.TopLeftY + viewport.Height)),
        };
        if (rectangle is PixelRectangle part)
        {
            area.Left = Math.Max(area.Left, part.Left);
            area.Top = Math.Max(area.Top, part.Top);
            area.Right = Math.Min(area.Right, part.Right);
            area.Bottom = Math.Min(area.Bottom, part.Bottom);
        }
        flags &= ClearFlags.Color | ClearFlags.Depth | ClearFlags.Stencil;
        if (area.Right <= area.Left || area.Bottom <= area.Top || flags == 0)
        {
            return GraphicsResult.Ok;
        }

        uint color = pipelineStates[(int)PipelineState.ClearColor];
        float depth = BitConverter.UInt32BitsToSingle(pipelineStates[(int)PipelineState.ClearZDepth]);
        byte stencil = (byte)pipelineStates[(int)PipelineState.ClearStencil];
        if (area.Left == 0 && area.Top == 0 && area.Right == buffers.Width && area.Bottom == buffers.Height)
        {
            device!.ClearWhole(flags, color, depth, stencil);
        }
        else
        {
            device!.ClearArea(area, flags, color, depth, stencil);
            InvalidateDrawState();
        }
        return GraphicsResult.Ok;
    }

    public GraphicsResult BeginScene()
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        inScene = true;
        return GraphicsResult.Ok;
    }

    public GraphicsResult EndScene()
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        inScene = false;
        return GraphicsResult.Ok;
    }

    public GraphicsResult Present()
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        if (capturePath != null)
        {
            string path = capturePath;
            capturePath = null;
            SaveFrame(path);
        }
        FrameEnded();

        int result = device!.Present(syncInterval);
        if (result == IDXGISwapChain1.ErrorDeviceRemoved || result == IDXGISwapChain1.ErrorDeviceReset)
        {
            Log.Fatal($"Liberty.Graphics: the Direct3D device was removed (0x{device.Device->GetDeviceRemovedReason():X8})");
            return GraphicsResult.Failed;
        }
        InvalidateDrawState();
        return result >= 0 ? GraphicsResult.Ok : GraphicsResult.Failed;
    }

    public GraphicsResult CaptureNextFrame(string? path)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        string extension = Path.GetExtension(path ?? "");
        if (path == null || (!extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".tga", StringComparison.OrdinalIgnoreCase)))
        {
            Log.Warning($"couldnt find appropriate extension for {path}");
            return path == null ? GraphicsResult.Invalid : GraphicsResult.Failed;
        }
        capturePath = path;
        return GraphicsResult.Ok;
    }

    private void SaveFrame(string path)
    {
        byte[]? frame = device!.ReadFrame();
        if (frame == null || !Bitmaps.Write(path, frame, (int)buffers.Width, (int)buffers.Height, (int)buffers.Width * 4))
        {
            Log.Warning($"Liberty.Graphics: the frame could not be saved as {path}");
        }
    }

    public byte[]? ReadFrame() => buffersCreated ? device!.ReadFrame() : null;

    public (uint Width, uint Height) FrameSize => buffersCreated ? (buffers.Width, buffers.Height) : (0, 0);

    public GraphicsResult SetViewport(int x, int y, int width, int height)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        viewport.TopLeftX = (uint)x;
        viewport.TopLeftY = (uint)y;
        viewport.Width = (uint)width;
        viewport.Height = (uint)height;
        InvalidateViewport();
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetViewport(out int x, out int y, out int width, out int height)
    {
        x = (int)viewport.TopLeftX;
        y = (int)viewport.TopLeftY;
        width = (int)viewport.Width;
        height = (int)viewport.Height;
        return buffersCreated ? GraphicsResult.Ok : GraphicsResult.Failed;
    }

    public GraphicsResult SetDepthRange(float lower, float upper)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        viewport.MinDepth = lower;
        viewport.MaxDepth = upper;
        InvalidateViewport();
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetDepthRange(out float lower, out float upper)
    {
        lower = viewport.MinDepth;
        upper = viewport.MaxDepth;
        return buffersCreated ? GraphicsResult.Ok : GraphicsResult.Failed;
    }

    public GraphicsResult SetGammaFunction(uint components, float gamma, float bias, float slope, float black)
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        if (abilities[(int)DeviceAbility.DeviceGamma] == 0)
        {
            return GraphicsResult.Unsupported;
        }
        float correction = 1.0f / gamma;
        for (int entry = 0; entry < 256; entry++)
        {
            float input = entry / 255.0f;
            float output = Math.Clamp(bias + MathF.Pow(slope * input + black, correction), 0.0f, 1.0f);
            ushort value = (ushort)(output * 65535.0f);
            for (int channel = 0; channel < 3; channel++)
            {
                if ((components & (1u << channel)) != 0)
                {
                    gammaRamp[channel * 256 + entry] = value;
                }
            }
        }
        if (buffers.Fullscreen != 0)
        {
            device!.SetGammaRamp(gammaRamp);
        }
        return GraphicsResult.Ok;
    }

    public GraphicsResult SetGammaCalibration(bool enable)
    {
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        return abilities[(int)DeviceAbility.DeviceGamma] == 0 || abilities[(int)DeviceAbility.Ability2] == 0 ? GraphicsResult.Unsupported : GraphicsResult.Ok;
    }

    private void ResetRenderStates()
    {
        foreach (StateDefault state in renderStateDefaults)
        {
            renderStates[state.State] = state.Value;
        }
    }

    private void ResetStageStates()
    {
        uint lastStage = Math.Min(pipelineStates[(int)PipelineState.BrokenMultitexture], StageCount - 1);
        for (uint stage = 0; stage <= lastStage; stage++)
        {
            ResetStage(stage);
            foreach (StateDefault state in StateTables.StageStates(stage))
            {
                stageStates[stage, state.State] = state.Value;
            }
        }
    }

    public GraphicsResult SetRenderState(RenderState state, uint value)
    {
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        if ((uint)state >= RenderStateCount)
        {
            return GraphicsResult.Failed;
        }
        renderStates[(int)state] = value;
        RenderStateChanged(state);
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetRenderState(RenderState state, out uint value)
    {
        value = 0;
        if (device == null || (uint)state >= RenderStateCount)
        {
            return GraphicsResult.Failed;
        }
        value = renderStates[(int)state];
        return GraphicsResult.Ok;
    }

    public GraphicsResult SetStageState(uint stage, StageState state, uint value)
    {
        if (device == null || stage >= StageCount || (uint)state >= StageStateCount)
        {
            return GraphicsResult.Failed;
        }
        stageStates[stage, (int)state] = value;
        StageStateChanged(stage, state);
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetStageState(uint stage, StageState state, out uint value)
    {
        value = 0;
        if (device == null || stage >= StageCount || (uint)state >= StageStateCount)
        {
            return GraphicsResult.Failed;
        }
        value = stageStates[stage, (int)state];
        return GraphicsResult.Ok;
    }
}
