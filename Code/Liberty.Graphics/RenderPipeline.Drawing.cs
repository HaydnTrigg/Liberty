using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Liberty.Graphics.FixedFunction;
using Liberty.Graphics.Interop;
using Liberty.Graphics.Resources;
using Liberty.Platform;

namespace Liberty.Graphics;

public sealed partial class RenderPipeline
{
    private const uint PrimitiveTriangleFan = D3D8Values.PrimitiveTriangleFan;

    private FixedFunctionDevice? fixedFunction;
    private bool transformsDirty = true;
    private bool lightingDirty = true;
    private bool stagesDirty = true;
    private bool drawDirty = true;
    private bool outputDirty = true;
    private uint samplersDirty = 0xFF;
    private uint texturesDirty = 0xFF;
    private DrawConstants drawConstants;
    private VertexFormat? boundFormat;

    private void ResetStage(uint stage)
    {
        ResetStageTexture(stage);
        textureTransforms[stage] = Matrix4x4.Identity;
    }

    private void StageTextureChanged(uint stage)
    {
        texturesDirty |= 1u << (int)stage;
        stagesDirty = true;
    }

    private void TextureLevelWritten(uint id, Texture texture, int face, int level, ReadOnlySpan<byte> data, int size) =>
        CensusTextureLevel(id, texture, face, level, data, size);



    private void ResetDrawState()
    {
        fixedFunction ??= new FixedFunctionDevice(device!);
        if (!fixedFunction.IsValid)
        {
            Log.Error("Liberty.Graphics: the fixed function shaders could not be made");
        }
        ResetTransforms();
        ResetLights();
        selectedVertexBuffer = 0;
        selectedIndexBuffer = 0;
        selectedBaseVertex = 0;
        InvalidateDrawState();
    }

    private void InvalidateDrawState()
    {
        transformsDirty = lightingDirty = stagesDirty = drawDirty = outputDirty = true;
        samplersDirty = texturesDirty = 0xFF;
        boundFormat = null;
    }

    private void InvalidateViewport() => outputDirty = drawDirty = true;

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
                outputDirty = true;
                break;
            case RenderState.Lighting or RenderState.Ambient or RenderState.LocalViewer or RenderState.NormalizeNormals or RenderState.ColorVertex or
                RenderState.DiffuseMaterialSource or RenderState.AmbientMaterialSource or RenderState.SpecularMaterialSource or
                RenderState.EmissiveMaterialSource:
                lightingDirty = true;
                break;
            case RenderState.SpecularEnable:
                lightingDirty = stagesDirty = true;
                break;
            case RenderState.TextureFactor or RenderState.FogEnable or RenderState.FogColor or RenderState.FogTableMode or RenderState.FogStart or
                RenderState.FogEnd or RenderState.FogDensity or RenderState.FogVertexMode or RenderState.RangeFogEnable or
                RenderState.AlphaTestEnable or RenderState.AlphaFunction or RenderState.AlphaReference:
                stagesDirty = true;
                break;
        }
    }

    private void StageStateChanged(uint stage, StageState state)
    {
        if (state is StageState.AddressU or StageState.AddressV or StageState.AddressW or StageState.BorderColor or StageState.MagnificationFilter or
            StageState.MinificationFilter or StageState.MipFilter or StageState.MipMapLodBias or StageState.MaxMipLevel or StageState.MaxAnisotropy)
        {
            samplersDirty |= 1u << (int)stage;
        }
        else
        {
            stagesDirty = true;
        }
    }

    private uint RenderStateOf(RenderState state) => renderStates[(int)state];

    private uint StageStateOf(int stage, StageState state) => stageStates[stage, (int)state];

    private void Flush(VertexFormat vertexFormat)
    {
        FixedFunctionDevice functions = fixedFunction!;
        ID3D11DeviceContext context = device!.Context;
        if (boundFormat == null)
        {
            functions.Bind();
        }
        if (boundFormat != vertexFormat)
        {
            context.IASetInputLayout(functions.Layout(vertexFormat));
            boundFormat = vertexFormat;
            drawDirty = true;
        }
        if (outputDirty)
        {
            WriteOutputStates(functions, context);
            outputDirty = false;
        }
        if (transformsDirty)
        {
            WriteTransforms(functions);
            transformsDirty = false;
        }
        if (lightingDirty)
        {
            WriteLighting(functions);
            lightingDirty = false;
        }
        if (stagesDirty)
        {
            WriteStages(functions);
            stagesDirty = false;
        }
        if (drawDirty || drawConstants.VertexFormat != (uint)vertexFormat)
        {
            WriteDrawConstants(functions, vertexFormat);
            drawDirty = false;
        }
        if (samplersDirty != 0 || texturesDirty != 0)
        {
            WriteTextures(functions, context);
        }
    }

    private void WriteOutputStates(FixedFunctionDevice functions, ID3D11DeviceContext context)
    {
        Viewport shifted = viewport;
        shifted.TopLeftX += 0.5f;
        shifted.TopLeftY += 0.5f;
        context.RSSetViewport(shifted);

        BlendKey blend = new(RenderStateOf(RenderState.AlphaBlendEnable) != 0, RenderStateOf(RenderState.SourceBlend),
            RenderStateOf(RenderState.DestinationBlend), RenderStateOf(RenderState.BlendOperation), RenderStateOf(RenderState.ColorWriteEnable));
        context.OMSetBlendState(functions.Blend(blend), 0xFFFFFFFF);

        DepthStencilKey depth = new(RenderStateOf(RenderState.ZEnable) != 0, RenderStateOf(RenderState.ZWriteEnable) != 0,
            RenderStateOf(RenderState.ZFunction), RenderStateOf(RenderState.StencilEnable) != 0, RenderStateOf(RenderState.StencilFail),
            RenderStateOf(RenderState.StencilZFail), RenderStateOf(RenderState.StencilPass), RenderStateOf(RenderState.StencilFunction),
            (byte)RenderStateOf(RenderState.StencilMask), (byte)RenderStateOf(RenderState.StencilWriteMask));
        context.OMSetDepthStencilState(functions.DepthStencil(depth), RenderStateOf(RenderState.StencilReference) & 0xFF);

        int depthBias = (int)MathF.Round(-(float)RenderStateOf(RenderState.ZBias) * (1 << 24) / 65535.0f);
        context.RSSetState(functions.Rasterizer(new RasterizerKey(RenderStateOf(RenderState.FillMode), RenderStateOf(RenderState.CullMode), depthBias)));
    }

    private void WriteTransforms(FixedFunctionDevice functions)
    {
        TransformConstants constants = default;
        constants.Projection = projection;
        Matrix4x4 worldView = world * view;
        Matrix4x4.Invert(worldView, out Matrix4x4 inverse);
        constants.World = new WorldTransform { WorldView = worldView, Normal = Matrix4x4.Transpose(inverse) };
        functions.WriteConstants(0, constants);
    }

    private void WriteLighting(FixedFunctionDevice functions)
    {
        LightingConstants constants = default;
        WriteLights(ref constants);
        constants.MaterialDiffuse = material.Diffuse;
        constants.MaterialAmbient = material.Ambient;
        constants.MaterialSpecular = material.Specular;
        constants.MaterialEmissive = material.Emissive;
        constants.MaterialPower = material.Power;
        constants.GlobalAmbient = ColorOf(RenderStateOf(RenderState.Ambient));
        constants.Flags = (RenderStateOf(RenderState.Lighting) != 0 ? 1u : 0) | (RenderStateOf(RenderState.SpecularEnable) != 0 ? 2u : 0) |
            (RenderStateOf(RenderState.LocalViewer) != 0 ? 4u : 0) | (RenderStateOf(RenderState.NormalizeNormals) != 0 ? 8u : 0) |
            (RenderStateOf(RenderState.ColorVertex) != 0 ? 16u : 0);
        constants.MaterialSources = (RenderStateOf(RenderState.DiffuseMaterialSource) & 3) | (RenderStateOf(RenderState.AmbientMaterialSource) & 3) << 2 |
            (RenderStateOf(RenderState.SpecularMaterialSource) & 3) << 4 | (RenderStateOf(RenderState.EmissiveMaterialSource) & 3) << 6;
        functions.WriteConstants(1, constants);
    }

    private void WriteStages(FixedFunctionDevice functions)
    {
        PixelConstants constants = default;
        for (int stage = 0; stage < StageCount; stage++)
        {
            Texture? texture = TextureOf(stageTextures[stage]);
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
                TextureKind = texture == null ? 0u : texture.IsCube ? 2u : 1u,
                Transform = textureTransforms[stage],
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
        functions.WriteConstants(2, constants);
    }

    private void WriteDrawConstants(FixedFunctionDevice functions, VertexFormat vertexFormat)
    {
        DrawConstants constants = new()
        {
            VertexFormat = (uint)vertexFormat,
            FogFromW = projection.M14 != 0 || projection.M24 != 0 || projection.M34 != 0 || projection.M44 != 1 ? 1u : 0,
            Screen = new Vector4(viewport.TopLeftX, viewport.TopLeftY, viewport.Width, viewport.Height),
            DepthRange = new Vector4(viewport.MinDepth, viewport.MaxDepth, 0, 0),
        };
        for (int set = 0; set < StageCount; set++)
        {
            constants.TextureSizes[set] = set < vertexFormat.TextureSets() ? (uint)vertexFormat.TextureSetSize(set) : 4u;
        }
        drawConstants = constants;
        functions.WriteConstants(3, constants);
    }

    private void WriteTextures(FixedFunctionDevice functions, ID3D11DeviceContext context)
    {
        for (int stage = 0; stage < StageCount; stage++)
        {
            uint bit = 1u << stage;
            if ((texturesDirty & bit) != 0)
            {
                Texture? texture = TextureOf(stageTextures[stage]);
                ID3D11ShaderResourceView? plane = texture != null && !texture.IsCube ? texture.View : null;
                ID3D11ShaderResourceView? cube = texture != null && texture.IsCube ? texture.View : null;
                context.PSSetShaderResources((uint)stage, [plane]);
                context.PSSetShaderResources((uint)stage + StageCount, [cube]);
            }
            if ((samplersDirty & bit) != 0)
            {
                ID3D11SamplerState? sampler = functions.Sampler(new SamplerKey(StageStateOf(stage, StageState.MinificationFilter),
                    StageStateOf(stage, StageState.MagnificationFilter), StageStateOf(stage, StageState.MipFilter), StageStateOf(stage, StageState.AddressU),
                    StageStateOf(stage, StageState.AddressV), StageStateOf(stage, StageState.AddressW), StageStateOf(stage, StageState.BorderColor),
                    StageStateOf(stage, StageState.MaxMipLevel), StageStateOf(stage, StageState.MipMapLodBias), StageStateOf(stage, StageState.MaxAnisotropy)));
                context.PSSetSamplers((uint)stage, [sampler]);
            }
        }
        texturesDirty = samplersDirty = 0;
    }

    private static Vector4 ColorOf(uint color) => new(((color >> 16) & 0xFF) / 255f, ((color >> 8) & 0xFF) / 255f, (color & 0xFF) / 255f, (color >> 24) / 255f);

    private static uint PrimitiveCount(uint type, uint count) => type switch
    {
        1 => count,
        2 => count / 2,
        3 => count > 1 ? count - 1 : 0,
        4 => count / 3,
        5 or 6 => count > 2 ? count - 2 : 0,
        _ => 0,
    };

    private static uint ElementCount(uint type, uint primitives) => type switch
    {
        1 => primitives,
        2 => primitives * 2,
        3 => primitives + 1,
        5 => primitives + 2,
        _ => primitives * 3,
    };

    private bool CanDraw(string what)
    {
        if (!buffersCreated)
        {
            return false;
        }
        if (!inScene)
        {
            Log.Once(LogSeverity.Warning, "Draw outside scene", $"Liberty.Graphics: {what} outside of begin_scene / end_scene");
            return false;
        }
        return fixedFunction!.IsValid;
    }

    private void BindVertexBuffer(ID3D11Buffer? buffer, uint stride, uint offset) => device!.Context.IASetVertexBuffer(0, buffer, stride, offset);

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
        ID3D11Buffer? buffer = fixedFunction!.UploadIndices(indices, out uint offset);
        if (buffer == null)
        {
            return false;
        }
        device!.Context.IASetIndexBuffer(buffer, DxgiFormat.R16Uint, 0);
        startIndex = offset / 2;
        return true;
    }

    private void Topology(uint type) =>
        device!.Context.IASetPrimitiveTopology(type == PrimitiveTriangleFan ? PrimitiveTopology.TriangleList : (PrimitiveTopology)type);

    private static ushort[] FanOfVertices(uint first, uint count)
    {
        ushort[] fan = new ushort[count];
        for (uint vertex = 0; vertex < count; vertex++)
        {
            fan[vertex] = (ushort)(first + vertex);
        }
        return fan;
    }

    public void Draw<T>(uint type, VertexFormat vertexFormat, ReadOnlySpan<T> vertices, uint vertexCount) where T : unmanaged =>
        Draw(type, vertexFormat, MemoryMarshal.AsBytes(vertices), vertexCount);

    private void Draw(uint type, VertexFormat vertexFormat, ReadOnlySpan<byte> vertices, uint vertexCount)
    {
        if (vertices.IsEmpty || vertexCount == 0)
        {
            return;
        }
        uint primitives = PrimitiveCount(type, vertexCount);
        if (primitives == 0 || !CanDraw("draw_primitive"))
        {
            return;
        }
        uint stride = (uint)vertexFormat.Size();
        ReadOnlySpan<byte> drawn = vertices[..(int)(stride * vertexCount)];
        ID3D11Buffer? buffer = fixedFunction!.UploadVertices(drawn, stride, out uint offset);
        if (buffer == null)
        {
            return;
        }
        Flush(vertexFormat);
        BindVertexBuffer(buffer, stride, offset);
        Topology(type);
        TraceDraw("draw_primitive", type, vertexFormat, primitives, Tracing ? DataHash(drawn, default) : 0);
        if (type == PrimitiveTriangleFan)
        {
            if (!UploadFan(FanOfVertices(0, vertexCount), primitives, out uint startIndex))
            {
                return;
            }
            device!.Context.DrawIndexed(primitives * 3, startIndex, 0);
        }
        else
        {
            device!.Context.Draw(ElementCount(type, primitives), 0);
        }
        ForgetSelection();
    }

    public void DrawIndexed<T>(uint type, VertexFormat vertexFormat, ReadOnlySpan<T> vertices, uint vertexCount, ReadOnlySpan<ushort> indices,
        uint indexCount) where T : unmanaged =>
        DrawIndexed(type, vertexFormat, MemoryMarshal.AsBytes(vertices), vertexCount, indices, indexCount);

    private void DrawIndexed(uint type, VertexFormat vertexFormat, ReadOnlySpan<byte> vertices, uint vertexCount, ReadOnlySpan<ushort> indices, uint indexCount)
    {
        if (vertices.IsEmpty || vertexCount == 0 || indices.IsEmpty || indexCount == 0)
        {
            return;
        }
        uint primitives = PrimitiveCount(type, indexCount);
        if (primitives == 0 || !CanDraw("draw_indexed_primitive"))
        {
            return;
        }
        uint stride = (uint)vertexFormat.Size();
        ReadOnlySpan<byte> drawn = vertices[..(int)(stride * vertexCount)];
        ID3D11Buffer? buffer = fixedFunction!.UploadVertices(drawn, stride, out uint offset);
        if (buffer == null)
        {
            return;
        }
        Flush(vertexFormat);
        BindVertexBuffer(buffer, stride, offset);
        Topology(type);
        ReadOnlySpan<ushort> source = indices[..(int)indexCount];
        bool uploaded = type == PrimitiveTriangleFan ? UploadFan(source, primitives, out uint startIndex) :
            UploadIndices(source[..(int)ElementCount(type, primitives)], out startIndex);
        if (!uploaded)
        {
            return;
        }
        TraceDraw("draw_indexed_primitive", type, vertexFormat, primitives, Tracing ? DataHash(drawn, source) : 0);
        device!.Context.DrawIndexed(ElementCount(type, primitives), startIndex, 0);
        ForgetSelection();
    }

    private void ForgetSelection()
    {
        selectedVertexBuffer = 0;
        selectedIndexBuffer = 0;
    }

    private bool BindSelectedVertexBuffer(out VertexFormat vertexFormat)
    {
        vertexFormat = VertexFormat.None;
        GeometryBuffer? buffer = VertexBufferOf(selectedVertexBuffer);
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

    public void DrawVertexBuffer(uint type, uint vertexBuffer, uint start, uint vertexCount)
    {
        if (vertexBuffer == 0 || vertexCount == 0)
        {
            return;
        }
        uint primitives = PrimitiveCount(type, vertexCount);
        if (primitives == 0 || !CanDraw("draw_primitive_vb"))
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
        TraceDraw("draw_primitive_vb", type, vertexFormat, primitives,
            Tracing ? DataHash(VertexBufferOf(selectedVertexBuffer), start, vertexCount, default) : 0);
        if (type == PrimitiveTriangleFan)
        {
            if (!UploadFan(FanOfVertices(start, vertexCount), primitives, out uint startIndex))
            {
                return;
            }
            device!.Context.DrawIndexed(primitives * 3, startIndex, 0);
        }
        else
        {
            device!.Context.Draw(ElementCount(type, primitives), start);
        }
    }

    public GraphicsResult DrawIndexedVertexBuffer(uint type, uint vertexBuffer, uint baseVertex, uint vertexCount, ReadOnlySpan<ushort> indices,
        uint indexCount)
    {
        if (vertexBuffer == 0 || vertexCount == 0 || indices.IsEmpty || indexCount == 0)
        {
            return GraphicsResult.Invalid;
        }
        uint primitives = PrimitiveCount(type, indexCount);
        if (primitives == 0 || !CanDraw("draw_indexed_primitive_vb"))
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
        selectedIndexBuffer = SpecialId;
        selectedBaseVertex = baseVertex;
        return DrawSelectedIndices(type, start, indexCount, primitives, "draw_indexed_primitive_vb");
    }

    public GraphicsResult DrawSelected(uint type, uint startIndex, uint indexCount)
    {
        uint primitives = PrimitiveCount(type, indexCount);
        if (primitives == 0 || !CanDraw("draw_indexed_primitive"))
        {
            return GraphicsResult.Failed;
        }
        return DrawSelectedIndices(type, startIndex, indexCount, primitives, "IRPDraw::draw_indexed_primitive");
    }

    private GraphicsResult DrawSelectedIndices(uint type, uint startIndex, uint indexCount, uint primitives, string what)
    {
        GeometryBuffer? indexBuffer = IndexBufferOf(selectedIndexBuffer);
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
        TraceDraw(what, type, vertexFormat, primitives, Tracing && startIndex + indexCount <= indexBuffer.Count ?
            DataHash(VertexBufferOf(selectedVertexBuffer), selectedBaseVertex, 0, indexBuffer.Indices.Slice((int)startIndex, (int)indexCount)) : 0);
        if (type == PrimitiveTriangleFan)
        {
            if (startIndex + indexCount > indexBuffer.Count || !UploadFan(indexBuffer.Indices.Slice((int)startIndex, (int)indexCount), primitives, out uint fanStart))
            {
                return GraphicsResult.Failed;
            }
            device!.Context.DrawIndexed(primitives * 3, fanStart, (int)selectedBaseVertex);
            return GraphicsResult.Ok;
        }
        device!.Context.IASetIndexBuffer(indexBuffer.Buffer, DxgiFormat.R16Uint, 0);
        device!.Context.DrawIndexed(ElementCount(type, primitives), startIndex, (int)selectedBaseVertex);
        return GraphicsResult.Ok;
    }

    public GraphicsResult VerifyState()
    {
        if (!buffersCreated)
        {
            return GraphicsResult.Failed;
        }
        int lastStage = (int)Math.Min(pipelineStates[(int)PipelineState.BrokenMultitexture], StageCount - 1);
        if (StageStateOf(lastStage, StageState.ColorOperation) != (uint)TextureOperation.Disable ||
            StageStateOf(lastStage, StageState.AlphaOperation) != (uint)TextureOperation.Disable)
        {
            return GraphicsResult.Failed;
        }
        if (pipelineStates[(int)PipelineState.BrokenMod2X] != 0)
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
        fixedFunction?.Dispose();
        fixedFunction = null;
    }
}
