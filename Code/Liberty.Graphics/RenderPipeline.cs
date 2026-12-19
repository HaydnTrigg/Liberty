using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using Liberty.Files.Profile;
using Liberty.Graphics.Interop;
using Liberty.Graphics.Resources;
using Liberty.Platform;

namespace Liberty.Graphics;

public sealed class RenderPipeline : IDisposable
{
    private readonly HashSet<PipelineVertexBuffer> _vertexBuffers = [];
    private readonly HashSet<PipelineIndexBuffer> _indexBuffers = [];
    private uint _vertexBufferIds;
    private uint _indexBufferIds;

    private void StopResources()
    {
        foreach (PipelineVertexBuffer buffer in _vertexBuffers)
        {
            buffer.Resource?.Dispose();
            buffer.Resource = null;
        }
        foreach (PipelineIndexBuffer buffer in _indexBuffers)
        {
            buffer.Resource?.Dispose();
            buffer.Resource = null;
        }
        _vertexBuffers.Clear();
        _indexBuffers.Clear();
        StopTextures();
        _state.Dispose();
    }

    public PipelineVertexBuffer CreateVertexBuffer<T>(VertexFormat vertexFormat, ReadOnlySpan<T> vertices) where T : unmanaged
    {
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(vertices);
        if (GeometryBuffer.Create(_device, vertexFormat, bytes, _tracer.Tracing) is not GeometryBuffer buffer)
        {
            return PipelineVertexBuffer.None;
        }
        PipelineVertexBuffer vertexBuffer = new(this) { Id = ++_vertexBufferIds, Resource = buffer };
        _vertexBuffers.Add(vertexBuffer);
        return vertexBuffer;
    }

    public PipelineIndexBuffer CreateIndexBuffer(ReadOnlySpan<ushort> indices)
    {
        if (GeometryBuffer.Create(_device, VertexFormat.None, indices, _tracer.Tracing) is not GeometryBuffer buffer)
        {
            return PipelineIndexBuffer.None;
        }
        PipelineIndexBuffer indexBuffer = new(this) { Id = ++_indexBufferIds, Resource = buffer };
        _indexBuffers.Add(indexBuffer);
        return indexBuffer;
    }

    internal void Update<T>(GeometryBuffer? buffer, ReadOnlySpan<T> contents) where T : unmanaged => buffer?.Update(contents, _tracer.Tracing);

    internal void DestroyVertexBuffer(PipelineVertexBuffer vertexBuffer)
    {
        if (!_vertexBuffers.Remove(vertexBuffer))
        {
            return;
        }
        vertexBuffer.Resource?.Dispose();
        vertexBuffer.Resource = null;
    }

    internal void DestroyIndexBuffer(PipelineIndexBuffer indexBuffer)
    {
        if (!_indexBuffers.Remove(indexBuffer))
        {
            return;
        }
        indexBuffer.Resource?.Dispose();
        indexBuffer.Resource = null;
    }

    private readonly DrawTracer _tracer = new();

    private readonly FixedFunctionState _state = new();

    public DrawTrace? Trace
    {
        get => _tracer.Trace;
        set => _tracer.Trace = value;
    }

    private void TraceDraw(string call, PrimitiveType type, VertexFormat vertexFormat, uint primitives, PipelineVertexBuffer vertexBuffer,
        PipelineIndexBuffer indexBuffer, uint baseVertex, ulong dataHash)
    {
        if (_tracer.Tracing)
        {
            _tracer.Draw(call, type, vertexFormat, primitives, $"vb {vertexBuffer.Id} ib {indexBuffer.Id}+{baseVertex}", _state, dataHash);
        }
    }

    private static uint PrimitiveCount(PrimitiveType type, uint count) => type switch
    {
        PrimitiveType.PointList => count,
        PrimitiveType.LineList => count / 2,
        PrimitiveType.LineStrip => count > 1 ? count - 1 : 0,
        PrimitiveType.TriangleList => count / 3,
        PrimitiveType.TriangleStrip or PrimitiveType.TriangleFan => count > 2 ? count - 2 : 0,
        _ => 0,
    };

    private static uint ElementCount(PrimitiveType type, uint primitives) => type switch
    {
        PrimitiveType.PointList => primitives,
        PrimitiveType.LineList => primitives * 2,
        PrimitiveType.LineStrip => primitives + 1,
        PrimitiveType.TriangleStrip => primitives + 2,
        _ => primitives * 3,
    };

    private bool CanDraw(string call)
    {
        if (!_buffersCreated)
        {
            return false;
        }
        if (!_inScene)
        {
            Log.Once(LogSeverity.Warning, "Draw outside scene", $"Liberty.Graphics: {call} outside of BeginScene / EndScene");
            return false;
        }
        return _state.Functions.IsValid;
    }

    private void BindVertexBuffer(ID3D11Buffer? buffer, uint stride, uint offset) => _device.Context.IASetVertexBuffer(0, buffer, stride, offset);

    private bool UploadFan(ReadOnlySpan<ushort> fan, uint primitives, out uint startIndex)
    {
        startIndex = 0;
        ushort[] list = new ushort[primitives * 3];
        for (int primitive = 0; primitive < primitives; primitive++)
        {
            list[primitive * 3] = fan[0];
            list[primitive * 3 + 1] = fan[primitive + 1];
            list[primitive * 3 + 2] = fan[primitive + 2];
        }
        return UploadIndices(list, out startIndex);
    }

    private bool UploadIndices(ReadOnlySpan<ushort> indices, out uint startIndex)
    {
        startIndex = 0;
        ID3D11Buffer? buffer = _state.Functions.UploadIndices(indices, out uint offset);
        if (buffer == null)
        {
            return false;
        }
        _device.Context.IASetIndexBuffer(buffer, DxgiFormat.R16Uint, 0);
        startIndex = offset / 2;
        return true;
    }

    private void Topology(PrimitiveType type) =>
        _device.Context.IASetPrimitiveTopology(type == PrimitiveType.TriangleFan ? PrimitiveTopology.TriangleList : (PrimitiveTopology)type);

    private static ushort[] FanOfVertices(uint first, uint count)
    {
        ushort[] fan = new ushort[count];
        for (uint vertex = 0; vertex < count; vertex++)
        {
            fan[vertex] = (ushort)(first + vertex);
        }
        return fan;
    }

    public void Draw<T>(PrimitiveType type, VertexFormat vertexFormat, ReadOnlySpan<T> vertices, uint vertexCount) where T : unmanaged =>
        Draw(type, vertexFormat, MemoryMarshal.AsBytes(vertices), vertexCount);

    private void Draw(PrimitiveType type, VertexFormat vertexFormat, ReadOnlySpan<byte> vertices, uint vertexCount)
    {
        if (vertices.IsEmpty || vertexCount == 0)
        {
            return;
        }
        uint primitives = PrimitiveCount(type, vertexCount);
        if (primitives == 0 || !CanDraw(nameof(Draw)))
        {
            return;
        }
        uint stride = (uint)vertexFormat.Size();
        ReadOnlySpan<byte> drawn = vertices[..(int)(stride * vertexCount)];
        ID3D11Buffer? buffer = _state.Functions.UploadVertices(drawn, stride, out uint offset);
        if (buffer == null)
        {
            return;
        }
        _state.Flush(_device, vertexFormat);
        BindVertexBuffer(buffer, stride, offset);
        Topology(type);
        TraceDraw(nameof(Draw), type, vertexFormat, primitives, PipelineVertexBuffer.None, PipelineIndexBuffer.None, 0,
            _tracer.Tracing ? DrawTracer.DataHash(drawn, default) : 0);
        if (type == PrimitiveType.TriangleFan)
        {
            if (!UploadFan(FanOfVertices(0, vertexCount), primitives, out uint startIndex))
            {
                return;
            }
            _device.Context.DrawIndexed(primitives * 3, startIndex, 0);
        }
        else
        {
            _device.Context.Draw(ElementCount(type, primitives), 0);
        }
    }

    public void DrawIndexed<T>(PrimitiveType type, VertexFormat vertexFormat, ReadOnlySpan<T> vertices, uint vertexCount, ReadOnlySpan<ushort> indices,
        uint indexCount) where T : unmanaged =>
        DrawIndexed(type, vertexFormat, MemoryMarshal.AsBytes(vertices), vertexCount, indices, indexCount);

    private void DrawIndexed(PrimitiveType type, VertexFormat vertexFormat, ReadOnlySpan<byte> vertices, uint vertexCount, ReadOnlySpan<ushort> indices, uint indexCount)
    {
        if (vertices.IsEmpty || vertexCount == 0 || indices.IsEmpty || indexCount == 0)
        {
            return;
        }
        uint primitives = PrimitiveCount(type, indexCount);
        if (primitives == 0 || !CanDraw(nameof(DrawIndexed)))
        {
            return;
        }
        uint stride = (uint)vertexFormat.Size();
        ReadOnlySpan<byte> drawn = vertices[..(int)(stride * vertexCount)];
        ID3D11Buffer? buffer = _state.Functions.UploadVertices(drawn, stride, out uint offset);
        if (buffer == null)
        {
            return;
        }
        _state.Flush(_device, vertexFormat);
        BindVertexBuffer(buffer, stride, offset);
        Topology(type);
        ReadOnlySpan<ushort> source = indices[..(int)indexCount];
        bool uploaded = type == PrimitiveType.TriangleFan ? UploadFan(source, primitives, out uint startIndex) :
            UploadIndices(source[..(int)ElementCount(type, primitives)], out startIndex);
        if (!uploaded)
        {
            return;
        }
        TraceDraw(nameof(DrawIndexed), type, vertexFormat, primitives, PipelineVertexBuffer.None, PipelineIndexBuffer.None, 0,
            _tracer.Tracing ? DrawTracer.DataHash(drawn, source) : 0);
        _device.Context.DrawIndexed(ElementCount(type, primitives), startIndex, 0);
    }

    private bool Bind(PipelineVertexBuffer vertexBuffer, out VertexFormat vertexFormat)
    {
        vertexFormat = VertexFormat.None;
        GeometryBuffer? buffer = vertexBuffer.Resource;
        if (buffer?.Buffer == null)
        {
            Log.Once(LogSeverity.Warning, "Draw without vertex buffer", "Liberty.Graphics: a draw without its vertex buffer");
            return false;
        }
        vertexFormat = buffer.VertexFormat;
        _state.Flush(_device, vertexFormat);
        BindVertexBuffer(buffer.Buffer, (uint)buffer.Stride, 0);
        return true;
    }

    public bool DrawIndexedVertexBuffer(PrimitiveType type, PipelineVertexBuffer vertexBuffer, uint baseVertex, uint vertexCount, ReadOnlySpan<ushort> indices,
        uint indexCount)
    {
        if (vertexBuffer == PipelineVertexBuffer.None || vertexCount == 0 || indices.IsEmpty || indexCount == 0)
        {
            return false;
        }
        uint primitives = PrimitiveCount(type, indexCount);
        if (primitives == 0 || !CanDraw(nameof(DrawIndexedVertexBuffer)))
        {
            return false;
        }
        if (!Bind(vertexBuffer, out VertexFormat vertexFormat))
        {
            return false;
        }
        Topology(type);
        ReadOnlySpan<ushort> source = indices[..(int)indexCount];
        bool uploaded = type == PrimitiveType.TriangleFan ? UploadFan(source, primitives, out uint startIndex) :
            UploadIndices(source[..(int)ElementCount(type, primitives)], out startIndex);
        if (!uploaded)
        {
            return false;
        }
        TraceDraw(nameof(DrawIndexedVertexBuffer), type, vertexFormat, primitives, vertexBuffer, PipelineIndexBuffer.None, baseVertex,
            _tracer.Tracing ? DrawTracer.DataHash(vertexBuffer.Resource, baseVertex, 0, source) : 0);
        _device.Context.DrawIndexed(ElementCount(type, primitives), startIndex, (int)baseVertex);
        return true;
    }

    public bool Draw(PrimitiveType type, PipelineVertexBuffer vertexBuffer, PipelineIndexBuffer indexBuffer, uint baseVertex, uint startIndex, uint indexCount)
    {
        uint primitives = PrimitiveCount(type, indexCount);
        if (primitives == 0 || !CanDraw(nameof(Draw)))
        {
            return false;
        }
        if (indexBuffer.Resource is not GeometryBuffer indices)
        {
            Log.Once(LogSeverity.Warning, "Draw without index buffer", "Liberty.Graphics: an indexed draw without its index buffer");
            return false;
        }
        if (!Bind(vertexBuffer, out VertexFormat vertexFormat))
        {
            return false;
        }
        Topology(type);
        bool inRange = startIndex + indexCount <= indices.Count;
        ReadOnlySpan<ushort> drawn = inRange ? indices.Indices.Slice((int)startIndex, (int)indexCount) : default;
        TraceDraw(nameof(Draw), type, vertexFormat, primitives, vertexBuffer, indexBuffer, baseVertex,
            _tracer.Tracing && inRange ? DrawTracer.DataHash(vertexBuffer.Resource, baseVertex, 0, drawn) : 0);
        if (type == PrimitiveType.TriangleFan)
        {
            if (!inRange || !UploadFan(drawn, primitives, out uint fanStart))
            {
                return false;
            }
            _device.Context.DrawIndexed(primitives * 3, fanStart, (int)baseVertex);
            return true;
        }
        _device.Context.IASetIndexBuffer(indices.Buffer, DxgiFormat.R16Uint, 0);
        _device.Context.DrawIndexed(ElementCount(type, primitives), startIndex, (int)baseVertex);
        return true;
    }

    public bool VerifyState()
    {
        if (!_buffersCreated)
        {
            return false;
        }
        int lastStage = (int)_options.LastStage;
        if (_state.Stages[lastStage].ColorOperation != TextureOperation.Disable || _state.Stages[lastStage].AlphaOperation != TextureOperation.Disable)
        {
            return false;
        }
        if (_options.BrokenModulate2X)
        {
            for (int stage = 0; stage <= lastStage; stage++)
            {
                TextureOperation operation = _state.Stages[stage].ColorOperation;
                if (operation == TextureOperation.Disable)
                {
                    break;
                }
                if (operation == TextureOperation.Modulate2X)
                {
                    return false;
                }
            }
        }
        return true;
    }

    private readonly HashSet<PipelineTexture> _textures = [];
    private uint _textureIds;

    private PipelineTexture TrackTexture(Texture texture)
    {
        PipelineTexture tracked = new(this, ++_textureIds, texture);
        _textures.Add(tracked);
        return tracked;
    }

    public PipelineTexture CreateTexture(int width, int height, PixelFormat format, int levels)
    {
        if (format == PixelFormat.Unknown)
        {
            Log.Notice("RenderPipeline.CreateTexture: cannot find suitable texture format.");
            return PipelineTexture.None;
        }
        return Texture.Create(_device, format, width, height, levels, cube: false) is Texture texture ? TrackTexture(texture) : PipelineTexture.None;
    }

    internal void DestroyTexture(PipelineTexture texture)
    {
        if (!_textures.Remove(texture))
        {
            return;
        }
        _state.UnbindTexture(texture);
        texture.Resource?.Dispose();
        texture.Resource = null;
    }

    public bool SetTextureLevel(PipelineTexture handle, uint subsurface, int width, int height, int stride, PixelFormat format, ReadOnlySpan<byte> pixels,
        ReadOnlySpan<byte> alpha, ReadOnlySpan<byte> palette)
    {
        Texture? texture = handle.Resource;
        if (texture == null)
        {
            Log.Warning("SetTextureLevel: invalid texture handle passed");
            return false;
        }
        if (format == PixelFormat.Unknown)
        {
            Log.Warning("SetTextureLevel: invalid source format passed");
            return false;
        }

        _state.UnbindTexture(handle);
        if (subsurface != 0 && !_options.TextureLevels)
        {
            return true;
        }
        if (!texture.TrySubsurface(subsurface, out int face, out int level))
        {
            return false;
        }

        int levelWidth = texture.LevelWidth(level);
        int levelHeight = texture.LevelHeight(level);
        PixelLayout destinationLayout = texture.Format.Layout();
        if (texture.Format.IsCompressed() || format.IsCompressed() || destinationLayout.Bits == 0)
        {
            if (texture.Format != format || width != levelWidth || height != levelHeight)
            {
                Log.Warning("SetTextureLevel: compressed data of another format or size");
                return false;
            }
            texture.Upload(face, level, pixels, texture.Format.RowBytes(levelWidth));
            DrawTracer.TextureLevel(handle.Id, texture, face, level, pixels, texture.Format.LevelSize(levelWidth, levelHeight));
            return true;
        }

        int pitch = texture.Format.RowBytes(levelWidth);
        byte[] converted = new byte[pitch * levelHeight];
        PixelConversion.Convert(converted, levelWidth, levelHeight, pitch, destinationLayout, pixels, width, height, stride,
            format.Layout(), palette, alpha);
        texture.Upload(face, level, converted, pitch);
        DrawTracer.TextureLevel(handle.Id, texture, face, level, converted, converted.Length);
        return true;
    }

    public PipelineTexture LoadDds(ReadOnlySpan<byte> file, bool cube, string? name)
    {
        if ((cube && !Abilities.CubeMaps) || Dds.Load(_device, file, cube) is not Texture texture)
        {
            return PipelineTexture.None;
        }
        PipelineTexture loaded = TrackTexture(texture);
        DrawTracer.DdsFile(loaded.Id, texture, file);
        if (name != null)
        {
            SetTextureName(loaded, name);
        }
        return loaded;
    }

    public void SetTextureName(PipelineTexture texture, string? name)
    {
        if (texture.Resource == null)
        {
            return;
        }
        DrawTracer.TextureName(texture.Id, name);
    }

    public void SetTexture(uint stage, PipelineTexture texture)
    {
        if (stage >= StageCount)
        {
            return;
        }
        if (!_options.Textures)
        {
            return;
        }
        if (_state.StageTexture((int)stage) != texture)
        {
            _state.SetStageTexture(stage, texture);
        }
    }

    private void StopTextures()
    {
        foreach (PipelineTexture texture in _textures)
        {
            texture.Resource?.Dispose();
            texture.Resource = null;
        }
        _textures.Clear();
        _state.ForgetTextures();
    }

    public bool ViewSpaceLights => _options.ViewSpaceLights;

    private bool IsViewFlipped => !ViewSpaceLights;

    public void SetWorld(Matrix4x4 world) => SetWorldView(world, _state.View);

    public void SetView(Matrix4x4 view) => SetWorldView(_state.World, FixedFunctionState.Mirrored(view));

    public void SetModelView(Matrix4x4 modelView) =>
        SetWorldView(IsViewFlipped ? modelView : FixedFunctionState.Mirrored(modelView), IsViewFlipped ? FixedFunctionState.Mirrored(Matrix4x4.Identity) : Matrix4x4.Identity);

    private void SetWorldView(Matrix4x4 world, Matrix4x4 view)
    {
        if (_buffersCreated)
        {
            _state.SetWorldView(world, view);
        }
    }

    public Matrix4x4 Projection
    {
        get => _state.Projection;
        set
        {
            if (_buffersCreated)
            {
                _state.Projection = value;
            }
        }
    }

    public void SetOrthographic(float left, float right, float bottom, float top, float nearZ, float farZ) =>
        Projection = new Matrix4x4
        {
            M11 = 2.0f / (right - left),
            M22 = 2.0f / (top - bottom),
            M33 = 2.0f / (farZ - nearZ),
            M41 = -(right + left) / (right - left),
            M42 = -(bottom + top) / (top - bottom),
            M43 = -nearZ / (farZ - nearZ),
            M44 = 1.0f,
        };

    public void SetPerspective(float fieldOfViewY, float aspect, float nearZ, float farZ)
    {
        if (nearZ <= 0.0f || farZ <= 0.0f || farZ == nearZ)
        {
            return;
        }
        float cotangent = 1.0f / MathF.Tan(fieldOfViewY * (MathF.PI / 180.0f));
        float inverseDepth = 1.0f / (farZ - nearZ);
        Projection = new Matrix4x4
        {
            M11 = cotangent / aspect,
            M22 = cotangent,
            M33 = farZ * inverseDepth,
            M34 = 1.0f,
            M43 = -farZ * nearZ * inverseDepth,
        };
    }

    public void SetTextureTransform(uint stage, Matrix4x4 transform)
    {
        if (_buffersCreated && stage < StageCount)
        {
            _state.SetTextureTransform(stage, transform);
        }
    }

    public PipelineLight CreateLight() => new(this);

    internal bool TrackLight(PipelineLight light)
    {
        if (!_buffersCreated)
        {
            return false;
        }
        _state.TrackLight(light);
        return true;
    }

    internal void LightsChanged() => _state.LightsChanged();

    internal void DestroyLight(PipelineLight light)
    {
        if (_buffersCreated && light.Index >= 0)
        {
            _state.DestroyLight(light);
        }
    }

    public void SetMaterial(in Material values)
    {
        if (!_buffersCreated)
        {
            return;
        }
        _state.Material = values;
    }

    public void GetMaterial(out Material values)
    {
        values = _state.Material;
    }

    private const uint MaxSyncInterval = 4;

    public const int StageCount = 8;

    private readonly GraphicsDevice _device;
    private PipelineOptions _options = PipelineOptions.Default;
    private readonly ushort[] _gammaRamp = new ushort[3 * 256];
    private BuffersInfo _buffers;
    private bool _buffersCreated;
    private bool _inScene;
    private uint _syncInterval;
    private string? _capturePath;

    private RenderPipeline(GraphicsDevice device, ProfileSection profile)
    {
        _device = device;
        _options = PipelineOptions.Read(profile);
        ClearColor = _options.ClearColor;
        Abilities = DeviceAbilities.Read(profile, device.MaxTextureSize);
        _state.UseProfile(profile);
        for (int entry = 0; entry < 256; entry++)
        {
            for (int channel = 0; channel < 3; channel++)
            {
                _gammaRamp[channel * 256 + entry] = (ushort)(entry * 257);
            }
        }
    }

    public static RenderPipeline? Create(ProfileSection profile)
    {
        if (GraphicsDevice.Create(GraphicsSettings.Debug) is not GraphicsDevice device)
        {
            Log.Warning("Liberty.Graphics: no Direct3D 11 device could be made");
            return null;
        }
        return new RenderPipeline(device, profile);
    }

    public void Dispose()
    {
        DestroyBuffers();
        StopResources();
        _device.Dispose();
    }

    public uint ClearColor { get; set; }

    public DeviceAbilities Abilities { get; }

    public void GetDisplayModeCount(out uint count)
    {
        count = (uint)_device.Modes.Count * 2;
    }

    public bool GetDisplayMode(uint index, out DisplayMode mode)
    {
        mode = default;
        return TryGetMode(index, out mode) && !IsBadMode(mode);
    }

    private bool IsBadMode(DisplayMode mode) => Abilities.BadModeWidth != 0 && mode.Width >= Abilities.BadModeWidth;

    private bool TryGetMode(uint index, out DisplayMode mode)
    {
        mode = default;
        GraphicsDevice device = _device;
        int count = device.Modes.Count;
        if (index >= count * 2)
        {
            return false;
        }
        OutputMode output = device.Modes[(int)(index % count)];
        mode = new DisplayMode
        {
            Width = output.Width,
            Height = output.Height,
            PixelFormat = index < count ? PixelFormat.X8R8G8B8 : PixelFormat.R5G6B5,
        };
        return true;
    }

    public bool CreateBuffers(nint window, in BuffersInfo requested, out BuffersInfo made)
    {
        made = default;
        DestroyBuffers();

        if (requested.ColorDepth is not (ColorDepth.Any or ColorDepth.Bits16 or ColorDepth.Bits32))
        {
            return false;
        }
        ColorDepth colorDepth = requested.ColorDepth == ColorDepth.Any ? ColorDepth.Bits32 : requested.ColorDepth;
        if (requested.Fullscreen && !HasMode(requested.Width, requested.Height, colorDepth))
        {
            Log.Warning($"Liberty.Graphics: CreateBuffers: no display mode {requested.Width} x {requested.Height} x {(uint)colorDepth}");
            return false;
        }

        uint depthBits = (uint)colorDepth;
        if (!ChooseDepthFormat(ref depthBits, requested.StencilBits, out uint stencilBits))
        {
            return false;
        }

        if (requested.Width == 0 || requested.Height == 0 || !_device.CreateTargets(window, requested.Width, requested.Height))
        {
            return false;
        }

        bool flip = requested.Flip && !_options.BrokenFlip;
        _syncInterval = global::Liberty.Platform.FrameClock.FixedFrameSeconds > 0 ? 0u : requested.Fullscreen ? Math.Min(requested.PresentationInterval, MaxSyncInterval) : requested.PresentationInterval != 0 ? 1u : 0u;

        _buffers = new BuffersInfo
        {
            Width = requested.Width,
            Height = requested.Height,
            ColorDepth = colorDepth,
            DepthBits = depthBits,
            StencilBits = stencilBits,
            PresentationInterval = requested.PresentationInterval,
            BufferCount = requested.Fullscreen && flip ? requested.BufferCount : 2,
            Flip = requested.Fullscreen == flip || requested.PresentationInterval == 0,
            Fullscreen = requested.Fullscreen,
        };
        made = _buffers;
        _buffersCreated = true;
        _inScene = false;
        _device.SetGammaRamp(_buffers.Fullscreen ? _gammaRamp : null);

        _state.Reset(_device, new Viewport { Width = _buffers.Width, Height = _buffers.Height, MinDepth = 0, MaxDepth = 1 }, IsViewFlipped, _options.LastStage);
        return true;
    }

    private bool HasMode(uint width, uint height, ColorDepth colorDepth)
    {
        for (uint index = 0; TryGetMode(index, out DisplayMode mode); index++)
        {
            if (mode.Width == width && mode.Height == height && mode.PixelFormat.Bits() == (int)colorDepth && !IsBadMode(mode))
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

    public void DestroyBuffers()
    {
        _device.DestroyTargets();
        _buffersCreated = false;
        _inScene = false;
    }

    public void Clear(bool clearColor, bool clearDepth, PixelRectangle? rectangle = null)
    {
        if (!_buffersCreated)
        {
            return;
        }
        Viewport viewport = _state.Viewport;
        PixelRectangle area = new()
        {
            Left = Math.Max(0, (int)viewport.TopLeftX),
            Top = Math.Max(0, (int)viewport.TopLeftY),
            Right = Math.Min((int)_buffers.Width, (int)(viewport.TopLeftX + viewport.Width)),
            Bottom = Math.Min((int)_buffers.Height, (int)(viewport.TopLeftY + viewport.Height)),
        };
        if (rectangle is PixelRectangle part)
        {
            area.Left = Math.Max(area.Left, part.Left);
            area.Top = Math.Max(area.Top, part.Top);
            area.Right = Math.Min(area.Right, part.Right);
            area.Bottom = Math.Min(area.Bottom, part.Bottom);
        }
        if (area.Right <= area.Left || area.Bottom <= area.Top || (!clearColor && !clearDepth))
        {
            return;
        }

        uint color = ClearColor;
        float depth = _options.ClearDepth;
        if (area.Left == 0 && area.Top == 0 && area.Right == _buffers.Width && area.Bottom == _buffers.Height)
        {
            _device.ClearWhole(clearColor, clearDepth, color, depth);
        }
        else
        {
            _device.ClearArea(area, clearColor, clearDepth, color, depth);
            _state.Invalidate();
        }
    }

    public bool BeginScene()
    {
        if (!_buffersCreated)
        {
            return false;
        }
        _inScene = true;
        return true;
    }

    public void EndScene()
    {
        if (!_buffersCreated)
        {
            return;
        }
        _inScene = false;
    }

    public bool Present()
    {
        if (!_buffersCreated)
        {
            return false;
        }
        if (_capturePath != null)
        {
            string path = _capturePath;
            _capturePath = null;
            SaveFrame(path);
        }
        _tracer.FrameEnded();

        GraphicsDevice device = _device;
        int result = device.Present(_syncInterval);
        if (result == IDXGISwapChain1.ErrorDeviceRemoved || result == IDXGISwapChain1.ErrorDeviceReset)
        {
            Log.Fatal($"Liberty.Graphics: the Direct3D device was removed (0x{device.Device.GetDeviceRemovedReason():X8})");
            return false;
        }
        _state.Invalidate();
        return result >= 0;
    }

    public bool CaptureNextFrame(string? path)
    {
        if (!_buffersCreated)
        {
            return false;
        }
        string extension = Path.GetExtension(path ?? "");
        if (path == null || (!extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".tga", StringComparison.OrdinalIgnoreCase)))
        {
            Log.Warning($"couldnt find appropriate extension for {path}");
            return false;
        }
        _capturePath = path;
        return true;
    }

    private void SaveFrame(string path)
    {
        byte[]? frame = _device.ReadFrame();
        if (frame == null || !Bitmaps.Write(path, frame, (int)_buffers.Width, (int)_buffers.Height, (int)_buffers.Width * 4))
        {
            Log.Warning($"Liberty.Graphics: the frame could not be saved as {path}");
        }
    }

    public void SetViewport(int x, int y, int width, int height)
    {
        if (!_buffersCreated)
        {
            return;
        }
        _state.Viewport = _state.Viewport with { TopLeftX = (uint)x, TopLeftY = (uint)y, Width = (uint)width, Height = (uint)height };
    }

    public void GetViewport(out int x, out int y, out int width, out int height)
    {
        Viewport viewport = _state.Viewport;
        x = (int)viewport.TopLeftX;
        y = (int)viewport.TopLeftY;
        width = (int)viewport.Width;
        height = (int)viewport.Height;
    }

    public void SetDepthRange(float lower, float upper)
    {
        if (!_buffersCreated)
        {
            return;
        }
        _state.Viewport = _state.Viewport with { MinDepth = lower, MaxDepth = upper };
    }

    public void SetGammaFunction(float gamma, float bias, float slope, float black)
    {
        if (!_buffersCreated)
        {
            return;
        }
        float correction = 1.0f / gamma;
        for (int entry = 0; entry < 256; entry++)
        {
            float input = entry / 255.0f;
            float output = Math.Clamp(bias + MathF.Pow(slope * input + black, correction), 0.0f, 1.0f);
            ushort value = (ushort)(output * 65535.0f);
            for (int channel = 0; channel < 3; channel++)
            {
                _gammaRamp[channel * 256 + entry] = value;
            }
        }
        if (_buffers.Fullscreen)
        {
            _device.SetGammaRamp(_gammaRamp);
        }
    }

    public ref RenderStates States => ref _state.Render;

    public ref StageStates Stage(uint stage) => ref _state.Stages[stage];
}
