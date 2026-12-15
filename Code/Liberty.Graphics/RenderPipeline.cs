using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Liberty.Files;
using Liberty.Files.Profile;
using Liberty.Graphics.FixedFunction;
using Liberty.Graphics.Interop;
using Liberty.Graphics.Resources;
using Liberty.Platform;

namespace Liberty.Graphics;

public sealed class RenderPipeline : IDisposable
{
    private const uint ScratchIndexCount = 0x4000;
    private const uint ManagedGranularity = 1024;

    private readonly HandleTable<GeometryBuffer> _vertexBuffers = new();
    private readonly HandleTable<GeometryBuffer> _indexBuffers = new();
    private GeometryBuffer? _scratchIndices;
    private uint _copyVertexBuffer;

    private readonly Dictionary<uint, (VertexFormat Format, uint Count)> _managedBuffers = [];

    private readonly List<uint> _availableBuffers = [];

    private uint _selectedVertexBuffer;

    private uint _selectedIndexBuffer;

    private uint _selectedBaseVertex;

    private GraphicsDevice StartedDevice => _device ?? throw new InvalidOperationException("The pipeline has no device.");

    private FixedFunctionDevice Functions => _fixedFunction ?? throw new InvalidOperationException("The pipeline has no fixed function objects.");

    private GeometryBuffer? VertexBufferOf(uint id) => id == 0 || id == SpecialId ? null : _vertexBuffers.Get(id);

    private GeometryBuffer? IndexBufferOf(uint id) => id == SpecialId ? _scratchIndices : id == 0 ? null : _indexBuffers.Get(id);

    private void StartResources()
    {
        _scratchIndices = new GeometryBuffer(StartedDevice, isIndexBuffer: true, dynamic: true);
    }

    private void StopResources()
    {
        ReleaseBufferMemory();
        foreach (GeometryBuffer buffer in _vertexBuffers.Values)
        {
            buffer.Dispose();
        }
        foreach (GeometryBuffer buffer in _indexBuffers.Values)
        {
            buffer.Dispose();
        }
        _vertexBuffers.Clear();
        _indexBuffers.Clear();
        _scratchIndices = null;
        _copyVertexBuffer = 0;
        StopTextures();
        StopDrawing();
    }

    private void ReleaseBufferMemory()
    {
        Array.Clear(_stageTextures);
        _selectedVertexBuffer = 0;
        _selectedIndexBuffer = 0;
        _selectedBaseVertex = 0;
        foreach (GeometryBuffer buffer in _vertexBuffers.Values)
        {
            buffer.Release();
        }
        foreach (GeometryBuffer buffer in _indexBuffers.Values)
        {
            buffer.Release();
        }
        CleanupVertexBuffers();
        _scratchIndices?.Release();
    }

    private void CreateBufferMemory() => _scratchIndices?.Create(VertexFormat.None, ScratchIndexCount);

    public GraphicsResult CreateVertexBuffer(VertexFormat vertexFormat, uint count, bool dynamic, out uint id)
    {
        id = 0;
        if (_device == null)
        {
            return GraphicsResult.Failed;
        }
        GeometryBuffer buffer = new(_device, isIndexBuffer: false, dynamic);
        if (!buffer.Create(vertexFormat, count))
        {
            Log.Warning("CreateVertexBuffer: the vertex buffer could not be made");
            return GraphicsResult.Failed;
        }
        id = _vertexBuffers.Add(buffer);
        return GraphicsResult.Ok;
    }

    public void DestroyVertexBuffer(uint id)
    {
        if (_device == null)
        {
            return;
        }
        GeometryBuffer? buffer = id == 0 || id == SpecialId ? null : _vertexBuffers.Remove(id);
        if (buffer == null)
        {
            return;
        }
        if (_selectedVertexBuffer == id)
        {
            SelectVertexBufferOrNone(0);
        }
        buffer.Dispose();
    }

    public GraphicsResult LockVertexBuffer(uint id, ref uint start, uint count, out Memory<byte> data)
    {
        data = default;
        GeometryBuffer? buffer = _device != null ? VertexBufferOf(id) : null;
        if (buffer == null)
        {
            return GraphicsResult.Invalid;
        }
        if (!buffer.Lock(start, count, out uint startAt))
        {
            Log.Warning("LockVertexBuffer: the vertex buffer could not be locked");
            return GraphicsResult.Failed;
        }
        start = startAt;
        data = buffer.LockedVertices;
        return GraphicsResult.Ok;
    }

    public void UnlockVertexBuffer(uint id)
    {
        GeometryBuffer? buffer = _device != null ? VertexBufferOf(id) : null;
        if (buffer == null)
        {
            return;
        }
        if (Tracing)
        {
            buffer.KeepCopy();
        }
        buffer.Unlock();
    }

    public GraphicsResult SelectVertexBuffer(uint id)
    {
        if (_device == null)
        {
            return GraphicsResult.Failed;
        }
        if (id == 0)
        {
            SelectVertexBufferOrNone(0);
            return GraphicsResult.Failed;
        }
        if (id == SpecialId)
        {
            id = _selectedVertexBuffer;
        }
        GeometryBuffer? buffer = VertexBufferOf(id);
        if (buffer == null || !buffer.HasMemory)
        {
            return GraphicsResult.Failed;
        }
        SelectVertexBufferOrNone(id);
        return GraphicsResult.Ok;
    }

    private void SelectVertexBufferOrNone(uint id) => _selectedVertexBuffer = id;

    public GraphicsResult IsVertexBuffer(uint id) =>
        _device != null && VertexBufferOf(id) is { HasMemory: true } ? GraphicsResult.Ok : GraphicsResult.Failed;

    public GraphicsResult GetCopyVertexBuffer(VertexFormat vertexFormat, uint count, out uint id)
    {
        id = 0;
        if (_device == null)
        {
            return GraphicsResult.Failed;
        }
        if (_copyVertexBuffer == 0)
        {
            _copyVertexBuffer = _vertexBuffers.Add(new GeometryBuffer(_device, isIndexBuffer: false, dynamic: true));
        }
        GeometryBuffer buffer = _vertexBuffers[_copyVertexBuffer];
        if (!buffer.Create(vertexFormat, Math.Max(buffer.HasMemory ? buffer.Count : 0, count)))
        {
            return GraphicsResult.Failed;
        }
        id = _copyVertexBuffer;
        SelectVertexBufferOrNone(id);
        return GraphicsResult.Ok;
    }

    public GraphicsResult AcquireVertexBuffer(VertexFormat vertexFormat, uint count, out VertexAcquire acquired)
    {
        acquired = default;
        if (_device == null)
        {
            return GraphicsResult.Failed;
        }
        VertexFormat items = vertexFormat & ~VertexFormat.TextureCountMask;
        VertexFormat sets = vertexFormat & VertexFormat.TextureCountMask;
        for (int index = 0; index < _availableBuffers.Count; index++)
        {
            uint id = _availableBuffers[index];
            (VertexFormat format, uint size) = _managedBuffers[id];
            if ((format & ~VertexFormat.TextureCountMask & items) != items || (format & VertexFormat.TextureCountMask) != sets || size < count)
            {
                continue;
            }
            uint start = 0;
            if (LockVertexBuffer(id, ref start, count, out Memory<byte> data) != GraphicsResult.Ok)
            {
                continue;
            }
            acquired = new VertexAcquire { VertexBuffer = id, VertexFormat = format, Offset = start, Data = data };
            SelectVertexBufferOrNone(id);
            _availableBuffers.RemoveAt(index);
            return GraphicsResult.Ok;
        }

        uint newCount = Math.Max(ManagedGranularity, (count + ManagedGranularity - 1) / ManagedGranularity * ManagedGranularity);
        if (CreateVertexBuffer(vertexFormat, newCount, dynamic: true, out uint created) != GraphicsResult.Ok)
        {
            Log.Warning("AcquireVertexBuffer: CreateVertexBuffer failed");
            return GraphicsResult.Failed;
        }
        uint offset = 0;
        if (LockVertexBuffer(created, ref offset, count, out Memory<byte> memory) != GraphicsResult.Ok)
        {
            Log.Warning("AcquireVertexBuffer: LockVertexBuffer failed");
            DestroyVertexBuffer(created);
            return GraphicsResult.Failed;
        }
        acquired = new VertexAcquire { VertexBuffer = created, VertexFormat = vertexFormat, Offset = offset, Data = memory };
        SelectVertexBufferOrNone(created);
        _managedBuffers[created] = (vertexFormat, newCount);
        Log.Notice($"AcquireVertexBuffer: {_managedBuffers.Count} managed vertex buffers");
        return GraphicsResult.Ok;
    }

    public void ReleaseVertexBuffer(uint id)
    {
        if (id == 0)
        {
            return;
        }
        GeometryBuffer? buffer = VertexBufferOf(id);
        if (Tracing)
        {
            buffer?.KeepCopy();
        }
        bool unlocked = buffer?.Unlock() == true;
        if (!unlocked)
        {
            Log.Warning("ReleaseVertexBuffer: the vertex buffer was not locked");
        }
        if (_managedBuffers.ContainsKey(id))
        {
            _availableBuffers.Add(id);
        }
    }

    public void CleanupVertexBuffers()
    {
        if (_device == null)
        {
            return;
        }
        if (_copyVertexBuffer != 0)
        {
            _vertexBuffers.Get(_copyVertexBuffer)?.Release();
        }
        foreach (uint id in _managedBuffers.Keys)
        {
            DestroyVertexBuffer(id);
        }
        _managedBuffers.Clear();
        _availableBuffers.Clear();
        _selectedVertexBuffer = 0;
        _selectedIndexBuffer = 0;
    }

    public GraphicsResult CreateIndexBuffer(uint count, bool dynamic, out uint id)
    {
        id = 0;
        if (_device == null)
        {
            return GraphicsResult.Failed;
        }
        GeometryBuffer buffer = new(_device, isIndexBuffer: true, dynamic);
        if (!buffer.Create(VertexFormat.None, count))
        {
            Log.Warning("CreateIndexBuffer: the index buffer could not be made");
            return GraphicsResult.Failed;
        }
        id = _indexBuffers.Add(buffer);
        return GraphicsResult.Ok;
    }

    public void DestroyIndexBuffer(uint id)
    {
        if (_device == null)
        {
            return;
        }
        GeometryBuffer? buffer = id == 0 || id == SpecialId ? null : _indexBuffers.Remove(id);
        if (buffer == null)
        {
            return;
        }
        if (_selectedIndexBuffer == id)
        {
            _selectedIndexBuffer = 0;
        }
        buffer.Dispose();
    }

    public GraphicsResult LockIndexBuffer(uint id, ref uint start, uint count, out Memory<ushort> indices)
    {
        indices = default;
        GeometryBuffer? buffer = _device != null ? IndexBufferOf(id) : null;
        if (buffer == null)
        {
            return GraphicsResult.Invalid;
        }
        if (!buffer.Lock(start, count, out uint startAt))
        {
            Log.Warning("LockIndexBuffer: the index buffer could not be locked");
            return GraphicsResult.Failed;
        }
        start = startAt;
        indices = buffer.LockedIndices;
        return GraphicsResult.Ok;
    }

    public GraphicsResult UnlockIndexBuffer(uint id)
    {
        GeometryBuffer? buffer = _device != null ? IndexBufferOf(id) : null;
        if (buffer == null)
        {
            return GraphicsResult.Invalid;
        }
        return buffer.Unlock() ? GraphicsResult.Ok : GraphicsResult.Failed;
    }

    public GraphicsResult SelectIndexBuffer(uint id, uint baseVertex)
    {
        if (_device == null)
        {
            return GraphicsResult.Failed;
        }
        if (id == 0)
        {
            _selectedIndexBuffer = 0;
            _selectedBaseVertex = 0;
            return GraphicsResult.Failed;
        }
        GeometryBuffer? buffer = IndexBufferOf(id);
        if (buffer == null || !buffer.HasMemory)
        {
            return GraphicsResult.Failed;
        }
        _selectedIndexBuffer = id;
        _selectedBaseVertex = baseVertex;
        return GraphicsResult.Ok;
    }

    public GraphicsResult IsIndexBuffer(uint id) =>
        _device != null && IndexBufferOf(id) is { HasMemory: true } ? GraphicsResult.Ok : GraphicsResult.Failed;

    private uint _frameNumber;

    private readonly uint _traceFrame = GraphicsSettings.TraceFrame;

    public DrawTrace? Trace { get; set; }

    private void TraceFrameEnded()
    {
        _frameNumber++;
        if (_traceFrame != 0 && _frameNumber == _traceFrame)
        {
            Log.Notice($"Liberty.Graphics: the draws of frame {_frameNumber} follow");
        }
    }

    private bool Tracing => Trace != null || (_traceFrame != 0 && _frameNumber + 1 == _traceFrame);

    private static ulong DataHash(ReadOnlySpan<byte> vertices, ReadOnlySpan<ushort> indices) =>
        Fnv.Append(Fnv.Append(Fnv.Start, vertices), MemoryMarshal.AsBytes(indices));

    private static ulong DataHash(GeometryBuffer? vertices, uint start, uint count, ReadOnlySpan<ushort> indices)
    {
        ulong hash = Fnv.Start;
        int total = indices.IsEmpty ? (int)count : indices.Length;
        for (int position = 0; position < total; position++)
        {
            uint vertex = start + (indices.IsEmpty ? (uint)position : indices[position]);
            hash = Fnv.Append(hash, vertices != null ? vertices.CopiedVertex(vertex) : default);
        }
        return Fnv.Append(hash, MemoryMarshal.AsBytes(indices));
    }

    private void TraceDraw(string call, PrimitiveType type, VertexFormat vertexFormat, uint primitives, ulong dataHash)
    {
        bool logged = _traceFrame != 0 && _frameNumber + 1 == _traceFrame;
        if (Trace == null && !logged)
        {
            return;
        }
        string line = $"{call} type {(uint)type} fvf 0x{(uint)vertexFormat:X} primitives {primitives} vb {_selectedVertexBuffer} ib {_selectedIndexBuffer}+{_selectedBaseVertex} " +
            $"textures {string.Join(',', _stageTextures)} states {StateHashes()} data {dataHash:X16}";
        Trace?.Record(line);
        if (logged)
        {
            Log.Notice($"draw: {line} {DescribeStates()}");
        }
    }

    private string StateHashes()
    {
        ulong lightHash = Fnv.Start;
        foreach (KeyValuePair<nuint, LightSlot> light in _lights)
        {
            if (light.Value.Enabled)
            {
                lightHash = Fnv.Append(lightHash, MemoryMarshal.AsBytes(new ReadOnlySpan<Light>(ref light.Value.Values)));
            }
        }
        ReadOnlySpan<ulong> parts =
        [
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(_renderStates.AsSpan())),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref _stageStates[0, 0], _stageStates.Length))),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(new ReadOnlySpan<Matrix4x4>(ref _view))),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(new ReadOnlySpan<Matrix4x4>(ref _projection))),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(new ReadOnlySpan<Matrix4x4>(ref _world))),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(_textureTransforms.AsSpan())),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(new ReadOnlySpan<Material>(ref _material))),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(new ReadOnlySpan<Interop.Viewport>(ref _viewport))),
            lightHash,
        ];
        StringBuilder text = new();
        foreach (ulong part in parts)
        {
            text.Append(text.Length == 0 ? "" : "/").Append(((uint)(part ^ (part >> 32))).ToString("X8"));
        }
        return text.ToString();
    }

    private string DescribeStates()
    {
        StringBuilder text = new("render");
        foreach (StateDefault<RenderState> state in _renderStateDefaults)
        {
            if (_renderStates[(int)state.State] != state.Value.Number)
            {
                text.Append($" {state.Key}={_renderStates[(int)state.State]:X}");
            }
        }
        for (uint stage = 0; stage < StageCount; stage++)
        {
            text.Append($" | stage {stage}:");
            foreach (StateDefault<StageState> state in StateTables.StageStates(stage))
            {
                if (_stageStates[stage, (int)state.State] != state.Value.Number)
                {
                    text.Append($" {state.Key}={_stageStates[stage, (int)state.State]:X}");
                }
            }
        }
        return text.ToString();
    }

    private static void CensusTextureLevel(uint id, Texture texture, int face, int level, ReadOnlySpan<byte> pixels, int size)
    {
        if (GraphicsSettings.TextureCensus)
        {
            ulong hash = Fnv.Append(Fnv.Start, pixels[..size]);
            Log.Notice($"TEXTURE CENSUS #{id} {texture.Format} {texture.Width}x{texture.Height} face {face} level {level} {hash:X16}");
        }
    }

    private static void CensusDdsFile(uint id, Texture texture, ReadOnlySpan<byte> file)
    {
        if (GraphicsSettings.TextureCensus)
        {
            Log.Notice($"TEXTURE CENSUS #{id} {texture.Format} {texture.Width}x{texture.Height} file {Fnv.Append(Fnv.Start, file):X16}");
        }
    }

    private static void CensusTextureName(uint id, string? name)
    {
        if (GraphicsSettings.TextureCensus)
        {
            Log.Notice($"TEXTURE CENSUS NAME #{id} {name}");
        }
    }

    private FixedFunctionDevice? _fixedFunction;

    private const uint AllStages = (1u << StageCount) - 1;

    private bool _transformsDirty = true;
    private bool _lightingDirty = true;
    private bool _stagesDirty = true;
    private bool _drawDirty = true;
    private bool _outputDirty = true;
    private uint _samplersDirty = AllStages;
    private uint _texturesDirty = AllStages;
    private DrawConstants _drawConstants;
    private VertexFormat? _boundFormat;

    private void ResetStage(uint stage)
    {
        ResetStageTexture(stage);
        _textureTransforms[stage] = Matrix4x4.Identity;
    }

    private void StageTextureChanged(uint stage)
    {
        _texturesDirty |= 1u << (int)stage;
        _stagesDirty = true;
    }

    private void TextureLevelWritten(uint id, Texture texture, int face, int level, ReadOnlySpan<byte> pixels, int size) =>
        CensusTextureLevel(id, texture, face, level, pixels, size);

    private void ResetDrawState()
    {
        _fixedFunction ??= new FixedFunctionDevice(StartedDevice);
        if (!_fixedFunction.IsValid)
        {
            Log.Error("Liberty.Graphics: the fixed function shaders could not be made");
        }
        ResetTransforms();
        ResetLights();
        _selectedVertexBuffer = 0;
        _selectedIndexBuffer = 0;
        _selectedBaseVertex = 0;
        InvalidateDrawState();
    }

    private void InvalidateDrawState()
    {
        _transformsDirty = _lightingDirty = _stagesDirty = _drawDirty = _outputDirty = true;
        _samplersDirty = _texturesDirty = AllStages;
        _boundFormat = null;
    }

    private void InvalidateViewport() => _outputDirty = _drawDirty = true;

    private void FrameEnded() => TraceFrameEnded();

    private void RenderStateChanged(RenderState state)
    {
        switch (state)
        {
            case RenderState.ZEnable or RenderState.ZWriteEnable or RenderState.ZFunction or RenderState.StencilEnable or RenderState.StencilFail or
                RenderState.StencilZFail or RenderState.StencilPass or RenderState.StencilFunction or RenderState.StencilReference or
                RenderState.StencilMask or RenderState.StencilWriteMask or RenderState.AlphaBlendEnable or RenderState.SourceBlend or
                RenderState.DestinationBlend or RenderState.BlendOperation or RenderState.ColorWriteEnable or RenderState.FillMode or
                RenderState.CullMode or RenderState.ZBias:
                _outputDirty = true;
                break;
            case RenderState.Lighting or RenderState.Ambient or RenderState.LocalViewer or RenderState.NormalizeNormals or RenderState.ColorVertex or
                RenderState.DiffuseMaterialSource or RenderState.AmbientMaterialSource or RenderState.SpecularMaterialSource or
                RenderState.EmissiveMaterialSource:
                _lightingDirty = true;
                break;
            case RenderState.SpecularEnable:
                _lightingDirty = _stagesDirty = true;
                break;
            case RenderState.TextureFactor or RenderState.FogEnable or RenderState.FogColor or RenderState.FogTableMode or RenderState.FogStart or
                RenderState.FogEnd or RenderState.FogDensity or RenderState.FogVertexMode or RenderState.RangeFogEnable or
                RenderState.AlphaTestEnable or RenderState.AlphaFunction or RenderState.AlphaReference:
                _stagesDirty = true;
                break;
        }
    }

    private void StageStateChanged(uint stage, StageState state)
    {
        if (state is StageState.AddressU or StageState.AddressV or StageState.AddressW or StageState.BorderColor or StageState.MagnificationFilter or
            StageState.MinificationFilter or StageState.MipFilter or StageState.MipMapLodBias or StageState.MaxMipLevel or StageState.MaxAnisotropy)
        {
            _samplersDirty |= 1u << (int)stage;
        }
        else
        {
            _stagesDirty = true;
        }
    }

    private uint RenderStateOf(RenderState state) => _renderStates[(int)state];

    private uint StageStateOf(int stage, StageState state) => _stageStates[stage, (int)state];

    private void Flush(VertexFormat vertexFormat)
    {
        FixedFunctionDevice functions = Functions;
        ID3D11DeviceContext context = StartedDevice.Context;
        if (_boundFormat == null)
        {
            functions.Bind();
        }
        if (_boundFormat != vertexFormat)
        {
            context.IASetInputLayout(functions.Layout(vertexFormat));
            _boundFormat = vertexFormat;
            _drawDirty = true;
        }
        if (_outputDirty)
        {
            WriteOutputStates(functions, context);
            _outputDirty = false;
        }
        if (_transformsDirty)
        {
            WriteTransforms(functions);
            _transformsDirty = false;
        }
        if (_lightingDirty)
        {
            WriteLighting(functions);
            _lightingDirty = false;
        }
        if (_stagesDirty)
        {
            WriteStages(functions);
            _stagesDirty = false;
        }
        if (_drawDirty || _drawConstants.VertexFormat != (uint)vertexFormat)
        {
            WriteDrawConstants(functions, vertexFormat);
            _drawDirty = false;
        }
        if (_samplersDirty != 0 || _texturesDirty != 0)
        {
            WriteTextures(functions, context);
        }
    }

    private void WriteOutputStates(FixedFunctionDevice functions, ID3D11DeviceContext context)
    {
        Viewport shifted = _viewport;
        shifted.TopLeftX += 0.5f;
        shifted.TopLeftY += 0.5f;
        context.RSSetViewport(shifted);

        BlendKey blend = new(RenderStateOf(RenderState.AlphaBlendEnable) != 0, (BlendFactor)RenderStateOf(RenderState.SourceBlend),
            (BlendFactor)RenderStateOf(RenderState.DestinationBlend), (BlendOperation)RenderStateOf(RenderState.BlendOperation),
            RenderStateOf(RenderState.ColorWriteEnable));
        context.OMSetBlendState(functions.Blend(blend), ID3D11DeviceContext.AllSamples);

        DepthStencilKey depth = new(RenderStateOf(RenderState.ZEnable) != 0, RenderStateOf(RenderState.ZWriteEnable) != 0,
            (CompareFunction)RenderStateOf(RenderState.ZFunction), RenderStateOf(RenderState.StencilEnable) != 0,
            (StencilOperation)RenderStateOf(RenderState.StencilFail), (StencilOperation)RenderStateOf(RenderState.StencilZFail),
            (StencilOperation)RenderStateOf(RenderState.StencilPass), (CompareFunction)RenderStateOf(RenderState.StencilFunction),
            (byte)RenderStateOf(RenderState.StencilMask), (byte)RenderStateOf(RenderState.StencilWriteMask));
        context.OMSetDepthStencilState(functions.DepthStencil(depth), RenderStateOf(RenderState.StencilReference) & 0xFF);

        int depthBias = (int)MathF.Round(-(float)RenderStateOf(RenderState.ZBias) * (1 << 24) / 65535.0f);
        context.RSSetState(functions.Rasterizer(new RasterizerKey((FillMode)RenderStateOf(RenderState.FillMode), (CullMode)RenderStateOf(RenderState.CullMode), depthBias)));
    }

    private void WriteTransforms(FixedFunctionDevice functions)
    {
        TransformConstants constants = default;
        constants.Projection = _projection;
        Matrix4x4 worldView = _world * _view;
        Matrix4x4.Invert(worldView, out Matrix4x4 inverse);
        constants.World = new WorldTransform { WorldView = worldView, Normal = Matrix4x4.Transpose(inverse) };
        functions.WriteConstants(FixedFunctionConstants.TransformSlot, constants);
    }

    private void WriteLighting(FixedFunctionDevice functions)
    {
        LightingConstants constants = default;
        WriteLights(ref constants);
        constants.MaterialDiffuse = _material.Diffuse;
        constants.MaterialAmbient = _material.Ambient;
        constants.MaterialSpecular = _material.Specular;
        constants.MaterialEmissive = _material.Emissive;
        constants.MaterialPower = _material.Power;
        constants.GlobalAmbient = ColorOf(RenderStateOf(RenderState.Ambient));
        constants.Flags = (RenderStateOf(RenderState.Lighting) != 0 ? LightingConstants.LightingEnable : 0) | (RenderStateOf(RenderState.SpecularEnable) != 0 ? LightingConstants.Specular : 0) |
            (RenderStateOf(RenderState.LocalViewer) != 0 ? LightingConstants.LocalViewer : 0) | (RenderStateOf(RenderState.NormalizeNormals) != 0 ? LightingConstants.NormalizeNormals : 0) |
            (RenderStateOf(RenderState.ColorVertex) != 0 ? LightingConstants.ColorVertex : 0);
        constants.MaterialSources = (RenderStateOf(RenderState.DiffuseMaterialSource) & 3) | (RenderStateOf(RenderState.AmbientMaterialSource) & 3) << 2 |
            (RenderStateOf(RenderState.SpecularMaterialSource) & 3) << 4 | (RenderStateOf(RenderState.EmissiveMaterialSource) & 3) << 6;
        functions.WriteConstants(FixedFunctionConstants.LightingSlot, constants);
    }

    private void WriteStages(FixedFunctionDevice functions)
    {
        PixelConstants constants = default;
        for (int stage = 0; stage < StageCount; stage++)
        {
            Texture? texture = TextureOf(_stageTextures[stage]);
            uint operation = StageStateOf(stage, StageState.ColorOperation);
            constants.Stages[stage] = new StageConstants
            {
                ColorOperation = operation,
                ColorArgument1 = StageStateOf(stage, StageState.ColorArgument1),
                ColorArgument2 = StageStateOf(stage, StageState.ColorArgument2),
                ColorArgument0 = StageStateOf(stage, StageState.ColorArgument0),
                AlphaOperation = StageStateOf(stage, StageState.AlphaOperation),
                AlphaArgument1 = StageStateOf(stage, StageState.AlphaArgument1),
                AlphaArgument2 = StageStateOf(stage, StageState.AlphaArgument2),
                AlphaArgument0 = StageStateOf(stage, StageState.AlphaArgument0),
                ResultArgument = StageStateOf(stage, StageState.ResultArgument),
                CoordinateIndex = StageStateOf(stage, StageState.TextureCoordinateIndex),
                TransformFlags = StageStateOf(stage, StageState.TextureTransformFlags),
                TextureKind = texture == null ? 0u : texture.IsCube ? StageConstants.TextureCube : StageConstants.Texture2D,
                Transform = _textureTransforms[stage],
            };
        }
        constants.TextureFactor = ColorOf(RenderStateOf(RenderState.TextureFactor));
        constants.FogColor = ColorOf(RenderStateOf(RenderState.FogColor));
        constants.FogParameters = new Vector4(BitConverter.UInt32BitsToSingle(RenderStateOf(RenderState.FogStart)),
            BitConverter.UInt32BitsToSingle(RenderStateOf(RenderState.FogEnd)), BitConverter.UInt32BitsToSingle(RenderStateOf(RenderState.FogDensity)), 0);
        constants.FogEnable = RenderStateOf(RenderState.FogEnable) != 0 ? 1u : 0;
        constants.FogTableMode = RenderStateOf(RenderState.FogTableMode);
        constants.FogVertexMode = RenderStateOf(RenderState.FogVertexMode);
        constants.RangeFog = RenderStateOf(RenderState.RangeFogEnable) != 0 ? 1u : 0;
        constants.AlphaTest = RenderStateOf(RenderState.AlphaTestEnable) != 0 ? 1u : 0;
        constants.AlphaFunction = RenderStateOf(RenderState.AlphaFunction);
        constants.AlphaReference = RenderStateOf(RenderState.AlphaReference);
        constants.SpecularEnable = RenderStateOf(RenderState.SpecularEnable) != 0 ? 1u : 0;
        constants.NoTexture = FixedFunctionConstants.NoTexture;
        functions.WriteConstants(FixedFunctionConstants.PixelSlot, constants);
    }

    private void WriteDrawConstants(FixedFunctionDevice functions, VertexFormat vertexFormat)
    {
        DrawConstants constants = new()
        {
            VertexFormat = (uint)vertexFormat,
            FogFromW = _projection.M14 != 0 || _projection.M24 != 0 || _projection.M34 != 0 || _projection.M44 != 1 ? 1u : 0,
            Screen = new Vector4(_viewport.TopLeftX, _viewport.TopLeftY, _viewport.Width, _viewport.Height),
            DepthRange = new Vector4(_viewport.MinDepth, _viewport.MaxDepth, 0, 0),
        };
        for (int set = 0; set < StageCount; set++)
        {
            constants.TextureSizes[set] = set < vertexFormat.TextureSets() ? (uint)vertexFormat.TextureSetSize(set) : 4u;
        }
        _drawConstants = constants;
        functions.WriteConstants(FixedFunctionConstants.DrawSlot, constants);
    }

    private void WriteTextures(FixedFunctionDevice functions, ID3D11DeviceContext context)
    {
        for (int stage = 0; stage < StageCount; stage++)
        {
            uint bit = 1u << stage;
            if ((_texturesDirty & bit) != 0)
            {
                Texture? texture = TextureOf(_stageTextures[stage]);
                ID3D11ShaderResourceView? plane = texture != null && !texture.IsCube ? texture.View : null;
                ID3D11ShaderResourceView? cube = texture != null && texture.IsCube ? texture.View : null;
                context.PSSetShaderResources((uint)stage, [plane]);
                context.PSSetShaderResources((uint)stage + StageCount, [cube]);
            }
            if ((_samplersDirty & bit) != 0)
            {
                ID3D11SamplerState? sampler = functions.Sampler(new SamplerKey((TextureFilter)StageStateOf(stage, StageState.MinificationFilter),
                    (TextureFilter)StageStateOf(stage, StageState.MagnificationFilter), (TextureFilter)StageStateOf(stage, StageState.MipFilter),
                    (TextureAddress)StageStateOf(stage, StageState.AddressU), (TextureAddress)StageStateOf(stage, StageState.AddressV),
                    (TextureAddress)StageStateOf(stage, StageState.AddressW), StageStateOf(stage, StageState.BorderColor),
                    StageStateOf(stage, StageState.MaxMipLevel), StageStateOf(stage, StageState.MipMapLodBias), StageStateOf(stage, StageState.MaxAnisotropy)));
                context.PSSetSamplers((uint)stage, [sampler]);
            }
        }
        _texturesDirty = _samplersDirty = 0;
    }

    private static Vector4 ColorOf(uint color) => new(((color >> 16) & 0xFF) / 255f, ((color >> 8) & 0xFF) / 255f, (color & 0xFF) / 255f, (color >> 24) / 255f);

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
        return Functions.IsValid;
    }

    private void BindVertexBuffer(ID3D11Buffer? buffer, uint stride, uint offset) => StartedDevice.Context.IASetVertexBuffer(0, buffer, stride, offset);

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
        ID3D11Buffer? buffer = Functions.UploadIndices(indices, out uint offset);
        if (buffer == null)
        {
            return false;
        }
        StartedDevice.Context.IASetIndexBuffer(buffer, DxgiFormat.R16Uint, 0);
        startIndex = offset / 2;
        return true;
    }

    private void Topology(PrimitiveType type) =>
        StartedDevice.Context.IASetPrimitiveTopology(type == PrimitiveType.TriangleFan ? PrimitiveTopology.TriangleList : (PrimitiveTopology)type);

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
        ID3D11Buffer? buffer = Functions.UploadVertices(drawn, stride, out uint offset);
        if (buffer == null)
        {
            return;
        }
        Flush(vertexFormat);
        BindVertexBuffer(buffer, stride, offset);
        Topology(type);
        TraceDraw(nameof(Draw), type, vertexFormat, primitives, Tracing ? DataHash(drawn, default) : 0);
        if (type == PrimitiveType.TriangleFan)
        {
            if (!UploadFan(FanOfVertices(0, vertexCount), primitives, out uint startIndex))
            {
                return;
            }
            StartedDevice.Context.DrawIndexed(primitives * 3, startIndex, 0);
        }
        else
        {
            StartedDevice.Context.Draw(ElementCount(type, primitives), 0);
        }
        ForgetSelection();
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
        ID3D11Buffer? buffer = Functions.UploadVertices(drawn, stride, out uint offset);
        if (buffer == null)
        {
            return;
        }
        Flush(vertexFormat);
        BindVertexBuffer(buffer, stride, offset);
        Topology(type);
        ReadOnlySpan<ushort> source = indices[..(int)indexCount];
        bool uploaded = type == PrimitiveType.TriangleFan ? UploadFan(source, primitives, out uint startIndex) :
            UploadIndices(source[..(int)ElementCount(type, primitives)], out startIndex);
        if (!uploaded)
        {
            return;
        }
        TraceDraw(nameof(DrawIndexed), type, vertexFormat, primitives, Tracing ? DataHash(drawn, source) : 0);
        StartedDevice.Context.DrawIndexed(ElementCount(type, primitives), startIndex, 0);
        ForgetSelection();
    }

    private void ForgetSelection()
    {
        _selectedVertexBuffer = 0;
        _selectedIndexBuffer = 0;
    }

    private bool BindSelectedVertexBuffer(out VertexFormat vertexFormat)
    {
        vertexFormat = VertexFormat.None;
        GeometryBuffer? buffer = VertexBufferOf(_selectedVertexBuffer);
        if (buffer == null || !buffer.HasMemory)
        {
            Log.Once(LogSeverity.Warning, "Draw without vertex buffer", "Liberty.Graphics: a draw without a vertex buffer selected");
            return false;
        }
        vertexFormat = buffer.VertexFormat;
        Flush(vertexFormat);
        BindVertexBuffer(buffer.Buffer, (uint)buffer.Stride, 0);
        return true;
    }

    public void DrawVertexBuffer(PrimitiveType type, uint vertexBuffer, uint start, uint vertexCount)
    {
        if (vertexBuffer == 0 || vertexCount == 0)
        {
            return;
        }
        uint primitives = PrimitiveCount(type, vertexCount);
        if (primitives == 0 || !CanDraw(nameof(DrawVertexBuffer)))
        {
            return;
        }
        if (vertexBuffer != SpecialId)
        {
            SelectVertexBufferOrNone(vertexBuffer);
        }
        if (!BindSelectedVertexBuffer(out VertexFormat vertexFormat))
        {
            return;
        }
        Topology(type);
        TraceDraw(nameof(DrawVertexBuffer), type, vertexFormat, primitives,
            Tracing ? DataHash(VertexBufferOf(_selectedVertexBuffer), start, vertexCount, default) : 0);
        if (type == PrimitiveType.TriangleFan)
        {
            if (!UploadFan(FanOfVertices(start, vertexCount), primitives, out uint startIndex))
            {
                return;
            }
            StartedDevice.Context.DrawIndexed(primitives * 3, startIndex, 0);
        }
        else
        {
            StartedDevice.Context.Draw(ElementCount(type, primitives), start);
        }
    }

    public GraphicsResult DrawIndexedVertexBuffer(PrimitiveType type, uint vertexBuffer, uint baseVertex, uint vertexCount, ReadOnlySpan<ushort> indices,
        uint indexCount)
    {
        if (vertexBuffer == 0 || vertexCount == 0 || indices.IsEmpty || indexCount == 0)
        {
            return GraphicsResult.Invalid;
        }
        uint primitives = PrimitiveCount(type, indexCount);
        if (primitives == 0 || !CanDraw(nameof(DrawIndexedVertexBuffer)))
        {
            return GraphicsResult.Failed;
        }

        uint start = 0;
        if (LockIndexBuffer(SpecialId, ref start, indexCount, out Memory<ushort> locked) != GraphicsResult.Ok)
        {
            return GraphicsResult.Failed;
        }
        indices[..(int)indexCount].CopyTo(locked.Span);
        UnlockIndexBuffer(SpecialId);

        if (vertexBuffer != SpecialId)
        {
            SelectVertexBufferOrNone(vertexBuffer);
        }
        _selectedIndexBuffer = SpecialId;
        _selectedBaseVertex = baseVertex;
        return DrawSelectedIndices(type, start, indexCount, primitives, nameof(DrawIndexedVertexBuffer));
    }

    public GraphicsResult DrawSelected(PrimitiveType type, uint startIndex, uint indexCount)
    {
        uint primitives = PrimitiveCount(type, indexCount);
        if (primitives == 0 || !CanDraw(nameof(DrawSelected)))
        {
            return GraphicsResult.Failed;
        }
        return DrawSelectedIndices(type, startIndex, indexCount, primitives, nameof(DrawSelected));
    }

    private GraphicsResult DrawSelectedIndices(PrimitiveType type, uint startIndex, uint indexCount, uint primitives, string call)
    {
        GeometryBuffer? indexBuffer = IndexBufferOf(_selectedIndexBuffer);
        if (indexBuffer == null || !indexBuffer.HasMemory)
        {
            Log.Once(LogSeverity.Warning, "Draw without index buffer", "Liberty.Graphics: an indexed draw without an index buffer selected");
            return GraphicsResult.Failed;
        }
        if (!BindSelectedVertexBuffer(out VertexFormat vertexFormat))
        {
            return GraphicsResult.Failed;
        }
        Topology(type);
        TraceDraw(call, type, vertexFormat, primitives, Tracing && startIndex + indexCount <= indexBuffer.Count ?
            DataHash(VertexBufferOf(_selectedVertexBuffer), _selectedBaseVertex, 0, indexBuffer.Indices.Slice((int)startIndex, (int)indexCount)) : 0);
        if (type == PrimitiveType.TriangleFan)
        {
            if (startIndex + indexCount > indexBuffer.Count || !UploadFan(indexBuffer.Indices.Slice((int)startIndex, (int)indexCount), primitives, out uint fanStart))
            {
                return GraphicsResult.Failed;
            }
            StartedDevice.Context.DrawIndexed(primitives * 3, fanStart, (int)_selectedBaseVertex);
            return GraphicsResult.Ok;
        }
        StartedDevice.Context.IASetIndexBuffer(indexBuffer.Buffer, DxgiFormat.R16Uint, 0);
        StartedDevice.Context.DrawIndexed(ElementCount(type, primitives), startIndex, (int)_selectedBaseVertex);
        return GraphicsResult.Ok;
    }

    public GraphicsResult VerifyState()
    {
        if (!_buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        int lastStage = (int)Math.Min(_pipelineStates[(int)PipelineState.BrokenMultitexture], StageCount - 1);
        if (StageStateOf(lastStage, StageState.ColorOperation) != (uint)TextureOperation.Disable ||
            StageStateOf(lastStage, StageState.AlphaOperation) != (uint)TextureOperation.Disable)
        {
            return GraphicsResult.Failed;
        }
        if (_pipelineStates[(int)PipelineState.BrokenMod2X] != 0)
        {
            for (int stage = 0; stage <= lastStage; stage++)
            {
                uint operation = StageStateOf(stage, StageState.ColorOperation);
                if (operation == (uint)TextureOperation.Disable)
                {
                    break;
                }
                if (operation == (uint)TextureOperation.Modulate2X)
                {
                    return GraphicsResult.Failed;
                }
            }
        }
        return GraphicsResult.Ok;
    }

    private void StopDrawing()
    {
        _fixedFunction?.Dispose();
        _fixedFunction = null;
    }

    public GraphicsResult CopyIndices(uint id, ref uint start, ReadOnlySpan<ushort> indices, uint count)
    {
        GraphicsResult result = LockIndexBuffer(id, ref start, count, out Memory<ushort> locked);
        if (result != GraphicsResult.Ok)
        {
            return result;
        }
        indices[..(int)count].CopyTo(locked.Span);
        return UnlockIndexBuffer(id);
    }

    public GraphicsResult CopyVertices(uint id, ref uint offset, VertexBufferDescription vertices, uint startVertex, uint count)
    {
        if (id == 0)
        {
            return GraphicsResult.Invalid;
        }
        uint vertexBuffer = id;
        if (id == SpecialId && GetCopyVertexBuffer(vertices.Format, count, out vertexBuffer) != GraphicsResult.Ok)
        {
            return GraphicsResult.Failed;
        }
        GeometryBuffer? buffer = _device != null ? VertexBufferOf(vertexBuffer) : null;
        if (buffer == null || !buffer.HasMemory)
        {
            return GraphicsResult.Invalid;
        }
        VertexFormat vertexFormat = buffer.VertexFormat;
        int stride = vertexFormat.Size();
        uint start = offset;
        bool lockedBefore = buffer.IsLocked;
        Span<byte> destination;
        if (lockedBefore)
        {
            destination = buffer.LockedVertices.Span[(int)(start * stride)..];
        }
        else
        {
            if (LockVertexBuffer(vertexBuffer, ref start, count, out Memory<byte> lockedNow) != GraphicsResult.Ok)
            {
                Log.Warning("CopyVertices: the vertex buffer could not be locked");
                return GraphicsResult.Failed;
            }
            destination = lockedNow.Span;
        }
        vertices.CopyTo(destination, vertexFormat, (int)startVertex, (int)count);
        if (!lockedBefore)
        {
            UnlockVertexBuffer(vertexBuffer);
        }
        offset = start;
        return GraphicsResult.Ok;
    }

    public const uint SpecialId = uint.MaxValue;

    private readonly HandleTable<Texture> _textures = new();

    private readonly uint[] _stageTextures = new uint[StageCount];

    private Texture? TextureOf(uint id) => id == 0 || id == SpecialId ? null : _textures.Get(id);

    private void UnbindTexture(uint id)
    {
        for (int stage = 0; stage < StageCount; stage++)
        {
            if (_stageTextures[stage] == id)
            {
                _stageTextures[stage] = 0;
                StageTextureChanged((uint)stage);
            }
        }
    }

    public GraphicsResult CreateTexture(int width, int height, PixelFormat format, int levels, out uint id)
    {
        id = 0;
        if (_device == null)
        {
            return GraphicsResult.Failed;
        }
        SurfaceFormat surfaceFormat = SurfaceFormats.FromPixelFormat(format);
        if (surfaceFormat == SurfaceFormat.Unknown)
        {
            Log.Notice("RenderPipeline.CreateTexture: cannot find suitable texture format.");
            return GraphicsResult.Failed;
        }
        Texture? texture = Texture.Create(_device, surfaceFormat, width, height, levels, cube: false);
        if (texture == null)
        {
            return GraphicsResult.Failed;
        }
        id = _textures.Add(texture);
        return GraphicsResult.Ok;
    }

    public void DestroyTexture(uint id)
    {
        if (_device == null)
        {
            return;
        }
        Texture? texture = id == 0 || id == SpecialId ? null : _textures.Remove(id);
        if (texture == null)
        {
            Log.Warning("DestroyTexture: invalid texture");
            return;
        }
        UnbindTexture(id);
        texture.Dispose();
    }

    public GraphicsResult IsTexture(uint id) => _device != null && TextureOf(id) != null ? GraphicsResult.Ok : GraphicsResult.Failed;

    private static bool TrySubsurface(Texture texture, uint subsurface, out int face, out int level)
    {
        face = texture.IsCube ? (int)subsurface : 0;
        level = texture.IsCube ? 0 : (int)subsurface;
        return subsurface < (texture.IsCube ? 6u : (uint)texture.Levels);
    }

    public GraphicsResult LockTexture(uint id, uint subsurface, out LockedLevel locked)
    {
        locked = default;
        if (_device == null)
        {
            return GraphicsResult.Failed;
        }
        Texture? texture = TextureOf(id);
        if (texture == null)
        {
            return GraphicsResult.Invalid;
        }
        if (!TrySubsurface(texture, subsurface, out int face, out int level))
        {
            return GraphicsResult.Failed;
        }
        byte[]? pixels = texture.Lock(face, level, out int pitch);
        if (pixels == null)
        {
            return GraphicsResult.Failed;
        }
        locked = new LockedLevel
        {
            Height = (uint)texture.LevelHeight(level),
            Pitch = (uint)pitch,
            Pixels = pixels,
            PixelFormat = SurfaceFormats.ToPixelFormat(texture.Format),
        };
        return GraphicsResult.Ok;
    }

    public void UnlockTexture(uint id, uint subsurface)
    {
        if (_device == null)
        {
            return;
        }
        Texture? texture = TextureOf(id);
        if (texture == null)
        {
            return;
        }
        if (!TrySubsurface(texture, subsurface, out int face, out int level))
        {
            return;
        }
        texture.Unlock(face, level);
    }

    public GraphicsResult GetTextureFormat(uint id, out PixelFormat format)
    {
        format = PixelFormat.Unknown;
        Texture? texture = _device != null ? TextureOf(id) : null;
        if (texture == null)
        {
            Log.Warning("GetTextureFormat: invalid texture");
            return GraphicsResult.Invalid;
        }
        format = SurfaceFormats.ToPixelFormat(texture.Format);
        return GraphicsResult.Ok;
    }

    public void GetTextureSize(uint id, out uint width, out uint height)
    {
        width = height = 0;
        Texture? texture = _device != null ? TextureOf(id) : null;
        if (texture == null)
        {
            Log.Warning("GetTextureSize: invalid texture");
            return;
        }
        width = (uint)texture.Width;
        height = (uint)texture.Height;
    }

    public GraphicsResult SetTextureLevel(uint id, uint subsurface, int width, int height, int stride, PixelFormat format, ReadOnlySpan<byte> pixels,
        ReadOnlySpan<byte> alpha, ReadOnlySpan<byte> palette)
    {
        if (_device == null)
        {
            return GraphicsResult.Failed;
        }
        Texture? texture = TextureOf(id);
        if (texture == null)
        {
            Log.Warning("SetTextureLevel: invalid texture handle passed");
            return GraphicsResult.Invalid;
        }
        if (format == PixelFormat.Unknown)
        {
            Log.Warning("SetTextureLevel: invalid source format passed");
            return GraphicsResult.Invalid;
        }

        UnbindTexture(id);
        if (subsurface != 0 && _pipelineStates[(int)PipelineState.TextureLod] == 0)
        {
            return GraphicsResult.Ok;
        }
        if (!TrySubsurface(texture, subsurface, out int face, out int level))
        {
            return GraphicsResult.Failed;
        }

        int levelWidth = texture.LevelWidth(level);
        int levelHeight = texture.LevelHeight(level);
        PixelFormat destinationFormat = SurfaceFormats.ToPixelFormat(texture.Format);
        PixelLayout destinationLayout = SurfaceFormats.Layout(SurfaceFormats.FromPixelFormat(destinationFormat));
        bool sourceFourCC = format >= PixelFormat.Dxt1;
        if (SurfaceFormats.IsCompressed(texture.Format) || sourceFourCC || destinationLayout.Bits == 0)
        {
            if (destinationFormat != format || width != levelWidth || height != levelHeight)
            {
                Log.Warning("SetTextureLevel: compressed data of another format or size");
                return GraphicsResult.Failed;
            }
            texture.Upload(face, level, pixels, SurfaceFormats.RowBytes(texture.Format, levelWidth));
            TextureLevelWritten(id, texture, face, level, pixels, SurfaceFormats.LevelSize(texture.Format, levelWidth, levelHeight));
            return GraphicsResult.Ok;
        }

        int pitch = SurfaceFormats.RowBytes(texture.Format, levelWidth);
        byte[] converted = new byte[pitch * levelHeight];
        PixelConversion.Convert(converted, levelWidth, levelHeight, pitch, destinationLayout, pixels, width, height, stride,
            SurfaceFormats.Layout(SurfaceFormats.FromPixelFormat(format)), palette, alpha);
        texture.Upload(face, level, converted, pitch);
        TextureLevelWritten(id, texture, face, level, converted, converted.Length);
        return GraphicsResult.Ok;
    }

    internal static GraphicsResult GetDdsInfo(ReadOnlySpan<byte> file, out DdsInfo info) => Dds.GetInfo(file, out info);

    public GraphicsResult LoadDds(ReadOnlySpan<byte> file, bool cube, string? name, out uint id)
    {
        id = 0;
        if (_device == null)
        {
            return GraphicsResult.Failed;
        }
        if (cube && _abilities[(int)DeviceAbility.TextureCubeMaps] == 0)
        {
            return GraphicsResult.NotImplemented;
        }
        Texture? texture = Dds.Load(_device, file, cube);
        if (texture == null)
        {
            return GraphicsResult.Failed;
        }
        id = _textures.Add(texture);
        CensusDdsFile(id, texture, file);
        if (name != null)
        {
            SetTextureName(id, name);
        }
        return GraphicsResult.Ok;
    }

    public void SetTextureName(uint id, string? name)
    {
        Texture? texture = _device != null ? TextureOf(id) : null;
        if (texture == null)
        {
            return;
        }
        CensusTextureName(id, name);
    }

    public void SetTexture(uint stage, uint id)
    {
        if (_device == null)
        {
            return;
        }
        if (stage >= StageCount)
        {
            return;
        }
        if (_pipelineStates[(int)PipelineState.Texture] == 0)
        {
            return;
        }
        id = id == SpecialId ? 0 : id;
        if (_stageTextures[stage] != id)
        {
            _stageTextures[stage] = id;
            StageTextureChanged(stage);
        }
    }

    private void ResetStageTexture(uint stage)
    {
        _stageTextures[stage] = 0;
        StageTextureChanged(stage);
    }

    private void StopTextures()
    {
        foreach (Texture texture in _textures.Values)
        {
            texture.Dispose();
        }
        _textures.Clear();
        Array.Clear(_stageTextures);
    }

    public enum TransformKind : uint
    {
        World,
        View,
        ModelView,
    }

    private sealed class LightSlot
    {
        public int Index;
        public bool Enabled;
        public Light Values;
    }

    private Matrix4x4 _view = Matrix4x4.Identity;
    private Matrix4x4 _projection = Matrix4x4.Identity;
    private Matrix4x4 _world = Matrix4x4.Identity;
    private readonly Matrix4x4[] _textureTransforms = new Matrix4x4[StageCount];
    private readonly Dictionary<nuint, LightSlot> _lights = [];
    private readonly List<bool> _lightIndexUsed = [];
    private Material _material;

    private static Matrix4x4 Mirrored(Matrix4x4 matrix)
    {
        matrix.M13 = -matrix.M13;
        matrix.M23 = -matrix.M23;
        matrix.M33 = -matrix.M33;
        matrix.M43 = -matrix.M43;
        return matrix;
    }

    private static Matrix4x4 FromTransform(ReadOnlySpan<float> transform) => new(
        transform[0], transform[3], transform[6], 0,
        transform[1], transform[4], transform[7], 0,
        transform[2], transform[5], transform[8], 0,
        transform[9], transform[10], transform[11], 1);

    private static Matrix4x4 FromMatrix4(ReadOnlySpan<float> matrix) => new(
        matrix[0], matrix[4], matrix[8], matrix[12],
        matrix[1], matrix[5], matrix[9], matrix[13],
        matrix[2], matrix[6], matrix[10], matrix[14],
        matrix[3], matrix[7], matrix[11], matrix[15]);

    private bool IsViewFlipped => _pipelineStates[(int)PipelineState.ViewSpaceLights] == 0;

    private void ResetTransforms()
    {
        bool flip = IsViewFlipped;
        _view = flip ? Mirrored(Matrix4x4.Identity) : Matrix4x4.Identity;
        _world = flip ? Matrix4x4.Identity : Mirrored(Matrix4x4.Identity);
        _projection = Matrix4x4.Identity;
        _transformsDirty = true;
    }

    public GraphicsResult SetTransform(TransformKind kind, ReadOnlySpan<float> transform)
    {
        Checked(transform, 12);
        if (!_buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        Matrix4x4 converted = FromTransform(transform);
        switch (kind)
        {
            case TransformKind.World:
                _world = converted;
                break;
            case TransformKind.View:
                _view = Mirrored(converted);
                break;
            case TransformKind.ModelView:
                bool flip = IsViewFlipped;
                _world = flip ? converted : Mirrored(converted);
                _view = flip ? Mirrored(Matrix4x4.Identity) : Matrix4x4.Identity;
                break;
            default:
                return GraphicsResult.Invalid;
        }
        _transformsDirty = true;
        _lightingDirty = true;
        return GraphicsResult.Ok;
    }

    public void SetProjection(ReadOnlySpan<float> matrix)
    {
        Checked(matrix, 16);
        if (!_buffersCreated)
        {
            return;
        }
        _projection = FromMatrix4(matrix);
        _transformsDirty = true;
        _drawDirty = true;
    }

    public void GetProjection(Span<float> matrix)
    {
        if (matrix.Length < 16)
        {
            throw new ArgumentException("16 values are needed", nameof(matrix));
        }
        if (!_buffersCreated)
        {
            return;
        }
        Matrix4x4 transposed = Matrix4x4.Transpose(_projection);
        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                matrix[row * 4 + column] = transposed[row, column];
            }
        }
    }

    private static void Checked(ReadOnlySpan<float> values, int count)
    {
        if (values.Length < count)
        {
            throw new ArgumentException($"{count} values are needed", nameof(values));
        }
    }

    public void SetOrthographic(float left, float right, float bottom, float top, float nearZ, float farZ)
    {
        if (!_buffersCreated)
        {
            return;
        }
        _projection = new Matrix4x4
        {
            M11 = 2.0f / (right - left),
            M22 = 2.0f / (top - bottom),
            M33 = 2.0f / (farZ - nearZ),
            M41 = -(right + left) / (right - left),
            M42 = -(bottom + top) / (top - bottom),
            M43 = -nearZ / (farZ - nearZ),
            M44 = 1.0f,
        };
        _transformsDirty = true;
        _drawDirty = true;
    }

    public void SetPerspective(float fieldOfViewY, float aspect, float nearZ, float farZ)
    {
        if (!_buffersCreated || nearZ <= 0.0f || farZ <= 0.0f || farZ == nearZ)
        {
            return;
        }
        float cotangent = 1.0f / MathF.Tan(fieldOfViewY * (MathF.PI / 180.0f));
        float inverseDepth = 1.0f / (farZ - nearZ);
        _projection = new Matrix4x4
        {
            M11 = cotangent / aspect,
            M22 = cotangent,
            M33 = farZ * inverseDepth,
            M34 = 1.0f,
            M43 = -farZ * nearZ * inverseDepth,
        };
        _transformsDirty = true;
        _drawDirty = true;
    }

    public void SetTextureTransform(uint stage, ReadOnlySpan<float> matrix)
    {
        Checked(matrix, 16);
        if (!_buffersCreated)
        {
            return;
        }
        if (stage >= StageCount)
        {
            return;
        }
        _textureTransforms[stage] = FromMatrix4(matrix);
        _stagesDirty = true;
    }

    private LightSlot TrackLight(nuint key)
    {
        if (_lights.TryGetValue(key, out LightSlot? slot))
        {
            return slot;
        }
        int index = _lightIndexUsed.IndexOf(false);
        if (index < 0)
        {
            index = _lightIndexUsed.Count;
            _lightIndexUsed.Add(true);
        }
        else
        {
            _lightIndexUsed[index] = true;
        }
        slot = new LightSlot { Index = index, Values = new Light { Type = LightType.Directional, Diffuse = new Vector4(1, 1, 1, 0), Direction = Vector3.UnitZ } };
        _lights[key] = slot;
        return slot;
    }

    public GraphicsResult SetLight(nuint key, in Light values)
    {
        if (!_buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        Light light = values;
        if (light.Type == LightType.Spot && light.Theta >= light.Phi)
        {
            light.Theta = 0;
            light.Falloff = 0;
        }
        TrackLight(key).Values = light;
        _lightingDirty = true;
        return GraphicsResult.Ok;
    }

    public GraphicsResult IsLight(nuint key) =>
        _buffersCreated && _lights.ContainsKey(key) ? GraphicsResult.Ok : GraphicsResult.Failed;

    public void DestroyLight(nuint key)
    {
        if (!_buffersCreated)
        {
            return;
        }
        if (_lights.Remove(key, out LightSlot? slot))
        {
            _lightIndexUsed[slot.Index] = false;
            _lightingDirty |= slot.Enabled;
        }
    }

    public void EnableLight(nuint key, bool enable)
    {
        if (!_buffersCreated)
        {
            return;
        }
        LightSlot slot = TrackLight(key);
        _lightingDirty |= slot.Enabled != enable;
        slot.Enabled = enable;
    }

    public void SetMaterial(in Material values)
    {
        if (!_buffersCreated)
        {
            return;
        }
        _material = values;
        _lightingDirty = true;
    }

    public void GetMaterial(out Material values)
    {
        values = _material;
    }

    private void ResetLights()
    {
        foreach (LightSlot slot in _lights.Values)
        {
            slot.Enabled = false;
        }
        _lightingDirty = true;
    }

    private void WriteLights(ref LightingConstants constants)
    {
        List<LightSlot> enabled = [];
        foreach (LightSlot slot in _lights.Values)
        {
            if (slot.Enabled)
            {
                enabled.Add(slot);
            }
        }
        enabled.Sort((left, right) => left.Index.CompareTo(right.Index));
        if (enabled.Count > FixedFunctionConstants.Lights)
        {
            Log.Once(LogSeverity.Warning, "Fixed function lights", $"Liberty.Graphics: {enabled.Count} lights on at once; the first {FixedFunctionConstants.Lights} are used");
        }

        int count = Math.Min(enabled.Count, FixedFunctionConstants.Lights);
        for (int index = 0; index < count; index++)
        {
            Light light = enabled[index].Values;
            Vector3 position = Vector3.Transform(light.Position, _view);
            Vector3 direction = Vector3.TransformNormal(light.Direction, _view);
            direction = direction.LengthSquared() > 0 ? Vector3.Normalize(direction) : direction;
            constants.Lights[index] = new LightConstants
            {
                Position = new Vector4(position, (float)light.Type),
                Direction = new Vector4(direction, light.Range),
                Diffuse = light.Diffuse,
                Specular = light.Specular,
                Ambient = light.Ambient,
                Attenuation = new Vector4(light.ConstantAttenuation, light.LinearAttenuation, light.QuadraticAttenuation, light.Falloff),
                Spot = new Vector4(MathF.Cos(light.Theta / 2), MathF.Cos(light.Phi / 2), 0, 0),
            };
        }
        constants.LightCount = (uint)count;
    }

    private const uint BitsPerPixel16 = 16;

    private const uint MaxSyncInterval = 4;

    public const int StageCount = 8;

    private const int RenderStateCount = 256;
    private const int StageStateCount = 32;
    private const uint BitsPerPixel32 = 32;

    private GraphicsDevice? _device;
    private StateDefault<RenderState>[] _renderStateDefaults = StateTables.RenderStates;
    private readonly uint[] _pipelineStates = new uint[(int)PipelineState.Count];
    private readonly uint[] _abilities = new uint[(int)DeviceAbility.Count];
    private readonly uint[] _renderStates = new uint[RenderStateCount];
    private readonly uint[,] _stageStates = new uint[StageCount, StageStateCount];
    private readonly ushort[] _gammaRamp = new ushort[3 * 256];
    private BuffersInfo _buffers;
    private bool _buffersCreated;
    private bool _inScene;
    private uint _syncInterval;
    private Viewport _viewport;
    private string? _capturePath;

    public bool IsStarted => _device != null;

    public GraphicsResult Startup(ProfileSection? profile)
    {
        profile ??= new ProfileSection(null);
        Shutdown();
        _device = GraphicsDevice.Create(GraphicsSettings.Debug);
        if (_device == null)
        {
            Log.Warning("Liberty.Graphics: no Direct3D 11 device could be made");
            return GraphicsResult.Failed;
        }

        foreach (StateDefault<PipelineState> state in StateTables.WithProfile(StateTables.PipelineStates, profile))
        {
            _pipelineStates[(int)state.State] = state.Value.Number;
        }
        StateDefault<DeviceAbility>[] abilityDefaults = StateTables.Abilities;
        foreach (StateDefault<DeviceAbility> ability in abilityDefaults)
        {
            _abilities[(int)ability.State] = ability.Value.Number;
        }
        _abilities[(int)DeviceAbility.TextureMaxWidth] = _device.MaxTextureSize;
        _abilities[(int)DeviceAbility.TextureMaxHeight] = _device.MaxTextureSize;
        foreach (StateDefault<DeviceAbility> ability in abilityDefaults)
        {
            if (ability.Key.Length != 0 && profile.GetValue(ability.Key) != null)
            {
                _abilities[(int)ability.State] = profile.GetUnsigned(ability.Key, ability.Value.Number);
            }
        }
        _renderStateDefaults = StateTables.WithProfile(StateTables.RenderStates, profile);
        for (int entry = 0; entry < 256; entry++)
        {
            for (int channel = 0; channel < 3; channel++)
            {
                _gammaRamp[channel * 256 + entry] = (ushort)(entry * 257);
            }
        }
        StartResources();
        return GraphicsResult.Ok;
    }

    public void Shutdown()
    {
        if (_device == null)
        {
            return;
        }
        DestroyBuffers();
        StopResources();
        _device.Dispose();
        _device = null;
    }

    public void Dispose() => Shutdown();

    public void SetPipelineState(PipelineState state, uint value)
    {
        if (_device == null)
        {
            return;
        }
        if (state >= PipelineState.Count)
        {
            return;
        }
        _pipelineStates[(int)state] = value;
    }

    public GraphicsResult GetPipelineState(PipelineState state, out uint value)
    {
        value = 0;
        if (_device == null)
        {
            return GraphicsResult.Failed;
        }
        if (state >= PipelineState.Count)
        {
            return GraphicsResult.Invalid;
        }
        value = _pipelineStates[(int)state];
        return GraphicsResult.Ok;
    }

    public GraphicsResult QueryAbility(DeviceAbility ability, out uint answer)
    {
        answer = 0;
        if (_device == null)
        {
            return GraphicsResult.Failed;
        }
        if (ability >= DeviceAbility.Count)
        {
            return GraphicsResult.Invalid;
        }
        answer = _abilities[(int)ability];
        return GraphicsResult.Ok;
    }

    public void GetDisplayModeCount(out uint count)
    {
        count = _device == null ? 0 : (uint)_device.Modes.Count * 2;
    }

    public GraphicsResult GetDisplayMode(uint index, out DisplayMode mode)
    {
        mode = default;
        if (_device == null || !TryGetMode(index, out mode))
        {
            return GraphicsResult.Failed;
        }
        uint badMode = _abilities[(int)DeviceAbility.DeviceBadMode];
        return badMode != 0 && mode.Width >= badMode ? GraphicsResult.NotFound : GraphicsResult.Ok;
    }

    private bool TryGetMode(uint index, out DisplayMode mode)
    {
        mode = default;
        GraphicsDevice device = StartedDevice;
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

    private static uint BitsOf(PixelFormat format) => format == PixelFormat.R5G6B5 ? BitsPerPixel16 : BitsPerPixel32;

    public GraphicsResult CreateBuffers(nint window, in BuffersInfo requested, out BuffersInfo made)
    {
        made = default;
        if (_device == null)
        {
            return GraphicsResult.Failed;
        }
        DestroyBuffers();

        uint adapter = uint.MaxValue;
        uint bits = BitsPerPixel32;
        if (requested.Fullscreen)
        {
            adapter = requested.Adapter;
            if (adapter > int.MaxValue)
            {
                uint wantedBits = requested.Format == uint.MaxValue ? BitsPerPixel32 : requested.Format;
                if (!SelectMode(requested.Width, requested.Height, wantedBits, out adapter))
                {
                    Log.Warning($"Liberty.Graphics: CreateBuffers: no display mode {requested.Width} x {requested.Height} x {wantedBits}");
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
            if (requested.Format != BitsPerPixel16 && requested.Format != BitsPerPixel32)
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

        if (requested.Width == 0 || requested.Height == 0 || !_device.CreateTargets(window, requested.Width, requested.Height))
        {
            return GraphicsResult.Failed;
        }

        bool flip = requested.Flip && _pipelineStates[(int)PipelineState.BrokenFlip] == 0;
        _syncInterval = global::Liberty.Platform.FrameClock.FixedFrameSeconds > 0 ? 0u : requested.Fullscreen ? Math.Min(requested.PresentationInterval, MaxSyncInterval) : requested.PresentationInterval != 0 ? 1u : 0u;

        _buffers = new BuffersInfo
        {
            Adapter = adapter,
            Width = requested.Width,
            Height = requested.Height,
            Format = bits,
            DepthBits = depthBits,
            StencilBits = stencilBits,
            PresentationInterval = requested.PresentationInterval,
            BufferCount = requested.Fullscreen && flip ? requested.BufferCount : 2,
            Flip = requested.Fullscreen == flip || requested.PresentationInterval == 0,
            Fullscreen = requested.Fullscreen,
        };
        made = _buffers;
        _buffersCreated = true;
        CreateBufferMemory();
        _inScene = false;
        _device.SetGammaRamp(_buffers.Fullscreen ? _gammaRamp : null);

        ResetRenderStates();
        ResetStageStates();
        _viewport = new Viewport { Width = _buffers.Width, Height = _buffers.Height, MinDepth = 0, MaxDepth = 1 };
        ResetDrawState();
        return GraphicsResult.Ok;
    }

    private bool SelectMode(uint width, uint height, uint bits, out uint index)
    {
        uint badMode = _abilities[(int)DeviceAbility.DeviceBadMode];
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

    public void DestroyBuffers()
    {
        if (_device == null)
        {
            return;
        }
        ReleaseBufferMemory();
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
        PixelRectangle area = new()
        {
            Left = Math.Max(0, (int)_viewport.TopLeftX),
            Top = Math.Max(0, (int)_viewport.TopLeftY),
            Right = Math.Min((int)_buffers.Width, (int)(_viewport.TopLeftX + _viewport.Width)),
            Bottom = Math.Min((int)_buffers.Height, (int)(_viewport.TopLeftY + _viewport.Height)),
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

        uint color = _pipelineStates[(int)PipelineState.ClearColor];
        float depth = BitConverter.UInt32BitsToSingle(_pipelineStates[(int)PipelineState.ClearZDepth]);
        if (area.Left == 0 && area.Top == 0 && area.Right == _buffers.Width && area.Bottom == _buffers.Height)
        {
            StartedDevice.ClearWhole(clearColor, clearDepth, color, depth);
        }
        else
        {
            StartedDevice.ClearArea(area, clearColor, clearDepth, color, depth);
            InvalidateDrawState();
        }
    }

    public GraphicsResult BeginScene()
    {
        if (!_buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        _inScene = true;
        return GraphicsResult.Ok;
    }

    public void EndScene()
    {
        if (!_buffersCreated)
        {
            return;
        }
        _inScene = false;
    }

    public GraphicsResult Present()
    {
        if (!_buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        if (_capturePath != null)
        {
            string path = _capturePath;
            _capturePath = null;
            SaveFrame(path);
        }
        FrameEnded();

        GraphicsDevice device = StartedDevice;
        int result = device.Present(_syncInterval);
        if (result == IDXGISwapChain1.ErrorDeviceRemoved || result == IDXGISwapChain1.ErrorDeviceReset)
        {
            Log.Fatal($"Liberty.Graphics: the Direct3D device was removed (0x{device.Device.GetDeviceRemovedReason():X8})");
            return GraphicsResult.Failed;
        }
        InvalidateDrawState();
        return result >= 0 ? GraphicsResult.Ok : GraphicsResult.Failed;
    }

    public GraphicsResult CaptureNextFrame(string? path)
    {
        if (!_buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        string extension = Path.GetExtension(path ?? "");
        if (path == null || (!extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".tga", StringComparison.OrdinalIgnoreCase)))
        {
            Log.Warning($"couldnt find appropriate extension for {path}");
            return path == null ? GraphicsResult.Invalid : GraphicsResult.Failed;
        }
        _capturePath = path;
        return GraphicsResult.Ok;
    }

    private void SaveFrame(string path)
    {
        byte[]? frame = StartedDevice.ReadFrame();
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
        _viewport.TopLeftX = (uint)x;
        _viewport.TopLeftY = (uint)y;
        _viewport.Width = (uint)width;
        _viewport.Height = (uint)height;
        InvalidateViewport();
    }

    public void GetViewport(out int x, out int y, out int width, out int height)
    {
        x = (int)_viewport.TopLeftX;
        y = (int)_viewport.TopLeftY;
        width = (int)_viewport.Width;
        height = (int)_viewport.Height;
    }

    public void SetDepthRange(float lower, float upper)
    {
        if (!_buffersCreated)
        {
            return;
        }
        _viewport.MinDepth = lower;
        _viewport.MaxDepth = upper;
        InvalidateViewport();
    }

    public void SetGammaFunction(float gamma, float bias, float slope, float black)
    {
        if (!_buffersCreated)
        {
            return;
        }
        if (_abilities[(int)DeviceAbility.DeviceGamma] == 0)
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
            StartedDevice.SetGammaRamp(_gammaRamp);
        }
    }

    private void ResetRenderStates()
    {
        foreach (StateDefault<RenderState> state in _renderStateDefaults)
        {
            _renderStates[(int)state.State] = state.Value.Number;
        }
    }

    private void ResetStageStates()
    {
        uint lastStage = Math.Min(_pipelineStates[(int)PipelineState.BrokenMultitexture], StageCount - 1);
        for (uint stage = 0; stage <= lastStage; stage++)
        {
            ResetStage(stage);
            foreach (StateDefault<StageState> state in StateTables.StageStates(stage))
            {
                _stageStates[stage, (int)state.State] = state.Value.Number;
            }
        }
    }

    public void SetAlphaBlendEnable(bool enable) => SetRenderState(RenderState.AlphaBlendEnable, enable);

    public void SetAlphaFunction(CompareFunction function) => SetRenderState(RenderState.AlphaFunction, function);

    public void SetAlphaReference(uint reference) => SetRenderState(RenderState.AlphaReference, new StateValue(reference));

    public void SetAlphaTestEnable(bool enable) => SetRenderState(RenderState.AlphaTestEnable, enable);

    public void SetAmbient(uint color) => SetRenderState(RenderState.Ambient, new StateValue(color));

    public void SetClipping(bool enable) => SetRenderState(RenderState.Clipping, enable);

    public void SetColorVertex(bool enable) => SetRenderState(RenderState.ColorVertex, enable);

    public void SetCullMode(CullMode mode) => SetRenderState(RenderState.CullMode, mode);

    public void SetDestinationBlend(BlendFactor factor) => SetRenderState(RenderState.DestinationBlend, factor);

    public void SetDitherEnable(bool enable) => SetRenderState(RenderState.DitherEnable, enable);

    public void SetFillMode(FillMode mode) => SetRenderState(RenderState.FillMode, mode);

    public void SetFogColor(uint color) => SetRenderState(RenderState.FogColor, new StateValue(color));

    public void SetFogDensity(float density) => SetRenderState(RenderState.FogDensity, new StateValue(BitConverter.SingleToUInt32Bits(density)));

    public void SetFogEnable(bool enable) => SetRenderState(RenderState.FogEnable, enable);

    public void SetFogEnd(float distance) => SetRenderState(RenderState.FogEnd, new StateValue(BitConverter.SingleToUInt32Bits(distance)));

    public void SetFogStart(float distance) => SetRenderState(RenderState.FogStart, new StateValue(BitConverter.SingleToUInt32Bits(distance)));

    public void SetFogTableMode(FogMode mode) => SetRenderState(RenderState.FogTableMode, mode);

    public void SetFogVertexMode(FogMode mode) => SetRenderState(RenderState.FogVertexMode, mode);

    public void SetLighting(bool enable) => SetRenderState(RenderState.Lighting, enable);

    public void SetLocalViewer(bool enable) => SetRenderState(RenderState.LocalViewer, enable);

    public void SetNormalizeNormals(bool enable) => SetRenderState(RenderState.NormalizeNormals, enable);

    public void SetRangeFogEnable(bool enable) => SetRenderState(RenderState.RangeFogEnable, enable);

    public void SetSourceBlend(BlendFactor factor) => SetRenderState(RenderState.SourceBlend, factor);

    public void SetZEnable(bool enable) => SetRenderState(RenderState.ZEnable, enable);

    public void SetZFunction(CompareFunction function) => SetRenderState(RenderState.ZFunction, function);

    public void SetZWriteEnable(bool enable) => SetRenderState(RenderState.ZWriteEnable, enable);

    public void SetTextureAddressU(uint stage, TextureAddress address) => SetStageState(stage, StageState.AddressU, address);

    public void SetTextureAddressV(uint stage, TextureAddress address) => SetStageState(stage, StageState.AddressV, address);

    public void SetAlphaArgument1(uint stage, TextureArgument argument) => SetStageState(stage, StageState.AlphaArgument1, argument);

    public void SetAlphaArgument2(uint stage, TextureArgument argument) => SetStageState(stage, StageState.AlphaArgument2, argument);

    public void SetAlphaOperation(uint stage, TextureOperation operation) => SetStageState(stage, StageState.AlphaOperation, operation);

    public void SetColorArgument1(uint stage, TextureArgument argument) => SetStageState(stage, StageState.ColorArgument1, argument);

    public void SetColorArgument2(uint stage, TextureArgument argument) => SetStageState(stage, StageState.ColorArgument2, argument);

    public void SetColorOperation(uint stage, TextureOperation operation) => SetStageState(stage, StageState.ColorOperation, operation);

    public void SetMagnificationFilter(uint stage, TextureFilter filter) => SetStageState(stage, StageState.MagnificationFilter, filter);

    public void SetMinificationFilter(uint stage, TextureFilter filter) => SetStageState(stage, StageState.MinificationFilter, filter);

    public void SetMipFilter(uint stage, TextureFilter filter) => SetStageState(stage, StageState.MipFilter, filter);

    public void SetTextureCoordinateGeneration(uint stage, TextureCoordinateGeneration generation) => SetStageState(stage, StageState.TextureCoordinateIndex, generation);

    public void SetTextureCoordinateIndex(uint stage, uint set) => SetStageState(stage, StageState.TextureCoordinateIndex, new StateValue(set));

    public void SetTextureTransformFlags(uint stage, TextureTransformFlags flags) => SetStageState(stage, StageState.TextureTransformFlags, flags);

    public void SetRenderState(RenderState state, StateValue value)
    {
        if (_device == null)
        {
            return;
        }
        if ((uint)state >= RenderStateCount)
        {
            return;
        }
        _renderStates[(int)state] = value.Number;
        RenderStateChanged(state);
    }

    public void GetRenderState(RenderState state, out StateValue value)
    {
        value = default;
        if (_device == null || (uint)state >= RenderStateCount)
        {
            return;
        }
        value = new StateValue(_renderStates[(int)state]);
    }

    public void SetStageState(uint stage, StageState state, StateValue value)
    {
        if (_device == null || stage >= StageCount || (uint)state >= StageStateCount)
        {
            return;
        }
        _stageStates[stage, (int)state] = value.Number;
        StageStateChanged(stage, state);
    }

    public void GetStageState(uint stage, StageState state, out StateValue value)
    {
        value = default;
        if (_device == null || stage >= StageCount || (uint)state >= StageStateCount)
        {
            return;
        }
        value = new StateValue(_stageStates[stage, (int)state]);
    }
}
