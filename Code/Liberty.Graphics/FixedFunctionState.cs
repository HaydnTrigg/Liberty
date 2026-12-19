using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Liberty.Files.Profile;
using Liberty.Graphics.FixedFunction;
using Liberty.Graphics.Interop;
using Liberty.Graphics.Resources;
using Liberty.Platform;

namespace Liberty.Graphics;

internal sealed class FixedFunctionState : IDisposable
{
    private const int StageCount = RenderPipeline.StageCount;
    private const uint AllStages = (1u << StageCount) - 1;

    public RenderStates Render = RenderStates.Default;
    public readonly StageStates[] Stages = new StageStates[StageCount];
    private RenderStates _defaults = RenderStates.Default;
    private RenderStates _flushedRender;
    private readonly StageStates[] _flushedStages = new StageStates[StageCount];
    private readonly Matrix4x4[] _textureTransforms = new Matrix4x4[StageCount];
    private readonly PipelineTexture[] _stageTextures = [.. Enumerable.Repeat(PipelineTexture.None, StageCount)];
    private readonly List<PipelineLight> _lightSlots = [];
    private FixedFunctionDevice? _functions;
    private Matrix4x4 _view = Matrix4x4.Identity;
    private Matrix4x4 _projection = Matrix4x4.Identity;
    private Matrix4x4 _world = Matrix4x4.Identity;
    private Material _material;
    private Viewport _viewport;
    private bool _transformsDirty = true;
    private bool _lightingDirty = true;
    private bool _stagesDirty = true;
    private bool _drawDirty = true;
    private bool _outputDirty = true;
    private uint _samplersDirty = AllStages;
    private uint _texturesDirty = AllStages;
    private DrawConstants _drawConstants;
    private VertexFormat? _boundFormat;

    public FixedFunctionDevice Functions => _functions ?? throw new InvalidOperationException("The pipeline has no fixed function objects.");

    public Matrix4x4 View => _view;

    public Matrix4x4 World => _world;

    public Matrix4x4 Projection
    {
        get => _projection;
        set
        {
            _projection = value;
            _transformsDirty = true;
            _drawDirty = true;
        }
    }

    public Material Material
    {
        get => _material;
        set
        {
            _material = value;
            _lightingDirty = true;
        }
    }

    public Viewport Viewport
    {
        get => _viewport;
        set
        {
            _viewport = value;
            _outputDirty = _drawDirty = true;
        }
    }

    public PipelineTexture StageTexture(int stage) => _stageTextures[stage];

    public static Matrix4x4 Mirrored(Matrix4x4 matrix)
    {
        matrix.M13 = -matrix.M13;
        matrix.M23 = -matrix.M23;
        matrix.M33 = -matrix.M33;
        matrix.M43 = -matrix.M43;
        return matrix;
    }

    public void UseProfile(ProfileSection profile) => _defaults = StateTables.WithProfile(profile);

    public void Reset(GraphicsDevice device, Viewport viewport, bool viewFlipped, uint lastStage)
    {
        Render = _defaults;
        for (uint stage = 0; stage <= lastStage; stage++)
        {
            SetStageTexture(stage, PipelineTexture.None);
            _textureTransforms[stage] = Matrix4x4.Identity;
            Stages[stage] = StageStates.Default(stage);
        }
        _viewport = viewport;
        _functions ??= new FixedFunctionDevice(device);
        if (!_functions.IsValid)
        {
            Log.Error("Liberty.Graphics: the fixed function shaders could not be made");
        }
        _view = viewFlipped ? Mirrored(Matrix4x4.Identity) : Matrix4x4.Identity;
        _world = viewFlipped ? Matrix4x4.Identity : Mirrored(Matrix4x4.Identity);
        _projection = Matrix4x4.Identity;
        foreach (PipelineLight light in _lightSlots)
        {
            light.SwitchOff();
        }
        Invalidate();
    }

    public void ForgetTextures() => Array.Fill(_stageTextures, PipelineTexture.None);

    public void Dispose()
    {
        _functions?.Dispose();
        _functions = null;
    }

    public void Invalidate()
    {
        _transformsDirty = _lightingDirty = _stagesDirty = _drawDirty = _outputDirty = true;
        _samplersDirty = _texturesDirty = AllStages;
        _boundFormat = null;
    }

    public void SetWorldView(Matrix4x4 world, Matrix4x4 view)
    {
        _world = world;
        _view = view;
        _transformsDirty = true;
        _lightingDirty = true;
    }

    public void SetTextureTransform(uint stage, Matrix4x4 transform)
    {
        _textureTransforms[stage] = transform;
        _stagesDirty = true;
    }

    public void SetStageTexture(uint stage, PipelineTexture texture)
    {
        _stageTextures[stage] = texture;
        _texturesDirty |= 1u << (int)stage;
        _stagesDirty = true;
    }

    public void UnbindTexture(PipelineTexture texture)
    {
        for (uint stage = 0; stage < StageCount; stage++)
        {
            if (_stageTextures[stage] == texture)
            {
                SetStageTexture(stage, PipelineTexture.None);
            }
        }
    }

    public void TrackLight(PipelineLight light)
    {
        if (light.Index < 0)
        {
            light.Index = _lightSlots.IndexOf(PipelineLight.None);
            if (light.Index < 0)
            {
                light.Index = _lightSlots.Count;
                _lightSlots.Add(light);
            }
            _lightSlots[light.Index] = light;
        }
    }

    public void LightsChanged() => _lightingDirty = true;

    public void DestroyLight(PipelineLight light)
    {
        _lightSlots[light.Index] = PipelineLight.None;
        _lightingDirty |= light.Enabled;
        light.Forget();
    }

    public void Flush(GraphicsDevice device, VertexFormat vertexFormat)
    {
        FixedFunctionDevice functions = Functions;
        ID3D11DeviceContext context = device.Context;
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
        FindChangedStates();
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

    private void FindChangedStates()
    {
        if (Render != _flushedRender)
        {
            _outputDirty |= OutputOf(Render) != OutputOf(_flushedRender);
            _lightingDirty |= LightingOf(Render) != LightingOf(_flushedRender);
            _stagesDirty |= PixelOf(Render) != PixelOf(_flushedRender);
            _flushedRender = Render;
        }
        for (int stage = 0; stage < StageCount; stage++)
        {
            if (Stages[stage] != _flushedStages[stage])
            {
                _stagesDirty = true;
                _samplersDirty |= SamplerOf(Stages[stage]) != SamplerOf(_flushedStages[stage]) ? 1u << stage : 0;
                _flushedStages[stage] = Stages[stage];
            }
        }
    }

    private static (BlendKey, DepthStencilKey, RasterizerKey, uint) OutputOf(in RenderStates states) =>
    (
        new BlendKey(states.AlphaBlendEnable, states.SourceBlend, states.DestinationBlend, states.BlendOperation, states.ColorWriteEnable),
        new DepthStencilKey(states.ZEnable, states.ZWriteEnable, states.ZFunction, states.StencilEnable, states.StencilFail, states.StencilZFail,
            states.StencilPass, states.StencilFunction, (byte)states.StencilMask, (byte)states.StencilWriteMask),
        new RasterizerKey(states.FillMode, states.CullMode, (int)MathF.Round(-(float)states.ZBias * (1 << 24) / 65535.0f)),
        states.StencilReference & 0xFF
    );

    private static (bool, bool, bool, bool, bool, uint, MaterialColorSource, MaterialColorSource, MaterialColorSource, MaterialColorSource) LightingOf(in RenderStates states) =>
        (states.Lighting, states.SpecularEnable, states.LocalViewer, states.NormalizeNormals, states.ColorVertex, states.Ambient, states.DiffuseMaterialSource,
            states.AmbientMaterialSource, states.SpecularMaterialSource, states.EmissiveMaterialSource);

    private static (uint, uint, float, float, float, bool, FogMode, FogMode, bool, bool, CompareFunction, uint, bool) PixelOf(in RenderStates states) =>
        (states.TextureFactor, states.FogColor, states.FogStart, states.FogEnd, states.FogDensity, states.FogEnable, states.FogTableMode, states.FogVertexMode,
            states.RangeFogEnable, states.AlphaTestEnable, states.AlphaFunction, states.AlphaReference, states.SpecularEnable);

    private static SamplerKey SamplerOf(in StageStates stage) => new(stage.MinificationFilter, stage.MagnificationFilter, stage.MipFilter, stage.AddressU,
        stage.AddressV, stage.AddressW, stage.BorderColor, stage.MaxMipLevel, stage.MipMapLodBias, stage.MaxAnisotropy);

    private void WriteOutputStates(FixedFunctionDevice functions, ID3D11DeviceContext context)
    {
        Viewport shifted = _viewport;
        shifted.TopLeftX += 0.5f;
        shifted.TopLeftY += 0.5f;
        context.RSSetViewport(shifted);
        (BlendKey blend, DepthStencilKey depth, RasterizerKey rasterizer, uint stencilReference) = OutputOf(Render);
        context.OMSetBlendState(functions.Blend(blend), ID3D11DeviceContext.AllSamples);
        context.OMSetDepthStencilState(functions.DepthStencil(depth), stencilReference);
        context.RSSetState(functions.Rasterizer(rasterizer));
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
        constants.GlobalAmbient = GraphicsDevice.ColorOf(Render.Ambient);
        constants.Flags = (Render.Lighting ? LightingConstants.LightingEnable : 0) | (Render.SpecularEnable ? LightingConstants.Specular : 0) |
            (Render.LocalViewer ? LightingConstants.LocalViewer : 0) | (Render.NormalizeNormals ? LightingConstants.NormalizeNormals : 0) |
            (Render.ColorVertex ? LightingConstants.ColorVertex : 0);
        constants.MaterialSources = ((uint)Render.DiffuseMaterialSource & 3) | ((uint)Render.AmbientMaterialSource & 3) << 2 |
            ((uint)Render.SpecularMaterialSource & 3) << 4 | ((uint)Render.EmissiveMaterialSource & 3) << 6;
        functions.WriteConstants(FixedFunctionConstants.LightingSlot, constants);
    }

    private void WriteStages(FixedFunctionDevice functions)
    {
        PixelConstants constants = default;
        for (int stage = 0; stage < StageCount; stage++)
        {
            Texture? texture = _stageTextures[stage].Resource;
            ref readonly StageStates states = ref Stages[stage];
            constants.Stages[stage] = new StageConstants
            {
                ColorOperation = (uint)states.ColorOperation,
                ColorArgument1 = (uint)states.ColorArgument1,
                ColorArgument2 = (uint)states.ColorArgument2,
                ColorArgument0 = (uint)states.ColorArgument0,
                AlphaOperation = (uint)states.AlphaOperation,
                AlphaArgument1 = (uint)states.AlphaArgument1,
                AlphaArgument2 = (uint)states.AlphaArgument2,
                AlphaArgument0 = (uint)states.AlphaArgument0,
                ResultArgument = (uint)states.ResultArgument,
                CoordinateIndex = states.TextureCoordinateIndex,
                TransformFlags = (uint)states.TextureTransformFlags,
                TextureKind = texture == null ? 0u : texture.IsCube ? StageConstants.TextureCube : StageConstants.Texture2D,
                Transform = _textureTransforms[stage],
            };
        }
        constants.TextureFactor = GraphicsDevice.ColorOf(Render.TextureFactor);
        constants.FogColor = GraphicsDevice.ColorOf(Render.FogColor);
        constants.FogParameters = new Vector4(Render.FogStart, Render.FogEnd, Render.FogDensity, 0);
        constants.FogEnable = Render.FogEnable ? 1u : 0;
        constants.FogTableMode = (uint)Render.FogTableMode;
        constants.FogVertexMode = (uint)Render.FogVertexMode;
        constants.RangeFog = Render.RangeFogEnable ? 1u : 0;
        constants.AlphaTest = Render.AlphaTestEnable ? 1u : 0;
        constants.AlphaFunction = (uint)Render.AlphaFunction;
        constants.AlphaReference = Render.AlphaReference;
        constants.SpecularEnable = Render.SpecularEnable ? 1u : 0;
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
                Texture? texture = _stageTextures[stage].Resource;
                ID3D11ShaderResourceView? plane = texture != null && !texture.IsCube ? texture.View : null;
                ID3D11ShaderResourceView? cube = texture != null && texture.IsCube ? texture.View : null;
                context.PSSetShaderResources((uint)stage, [plane]);
                context.PSSetShaderResources((uint)stage + StageCount, [cube]);
            }
            if ((_samplersDirty & bit) != 0)
            {
                context.PSSetSamplers((uint)stage, [functions.Sampler(SamplerOf(Stages[stage]))]);
            }
        }
        _texturesDirty = _samplersDirty = 0;
    }

    private void WriteLights(ref LightingConstants constants)
    {
        List<PipelineLight> enabled = _lightSlots.FindAll(light => light.Enabled);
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

    public string Hashes()
    {
        ulong lightHash = Fnv.Start;
        foreach (PipelineLight light in _lightSlots)
        {
            if (light.Enabled)
            {
                Light values = light.Values;
                lightHash = Fnv.Append(lightHash, MemoryMarshal.AsBytes(new ReadOnlySpan<Light>(ref values)));
            }
        }
        ReadOnlySpan<ulong> parts =
        [
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(new ReadOnlySpan<RenderStates>(ref Render))),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(Stages.AsSpan())),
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

    public string Describe()
    {
        StringBuilder text = new("render");
        foreach (StateKey<RenderStates> state in StateTables.Render)
        {
            if (state.Read(Render) != state.Read(_defaults))
            {
                text.Append($" {state.Key}={state.Read(Render):X}");
            }
        }
        for (uint stage = 0; stage < StageCount; stage++)
        {
            text.Append($" | stage {stage}:");
            StageStates defaults = StageStates.Default(stage);
            foreach (StateKey<StageStates> state in StateTables.Stage)
            {
                if (state.Read(Stages[stage]) != state.Read(defaults))
                {
                    text.Append($" {state.Key}={state.Read(Stages[stage]):X}");
                }
            }
        }
        return text.ToString();
    }
}
