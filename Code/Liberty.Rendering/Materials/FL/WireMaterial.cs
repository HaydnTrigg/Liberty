using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Rendering.Interop;

namespace Liberty.Rendering.Materials.FL;

public sealed class WireMaterial : WireMaterialBase
{
    public override string TypeName => "WireMaterial";

    public override bool Apply(MaterialContext? context)
    {
        pipeline.SetMaterial(material);
        SetRenderStates(color.W < 0.99 ? MaterialStates.RenderUnlitAlphaBlend : MaterialStates.RenderUnlitOpaque);
        pipeline.SetTexture(0, 0);
        SetStageStates(0, MaterialStates.StageDisable);
        return true;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, uint flags)
    {
        if (context.Vertices == null || vertexCount == 0 || indexCount == 0 || services.Instances is not IMaterialInstances instances)
        {
            return false;
        }

        if (instances.FindWireframe(context.Instance) is IWireframe wire)
        {
            if (startVertex == 0)
            {
                using ScopedRenderState lighting = new(pipeline, RenderState.Lighting, 1);
                using ScopedRenderState ambient = new(pipeline, RenderState.Ambient, packedColor);
                wire.Draw();
            }
            return true;
        }

        if (instances.FindMeshEdges(context.Instance) is not IMeshEdges mesh)
        {
            return false;
        }
        if (!LockEdges(mesh, out MeshEdges? edges))
        {
            return true;
        }

        int pointIndexCount = edges.PointIndices.Length;
        if (pipeline.AcquireVertexBuffer(VertexFormat.Xyz | VertexFormat.Diffuse, (uint)pointIndexCount, out VertexAcquire acquire) >= GraphicsResult.Ok)
        {
            int vertexSize = MaterialVertexFormat.SizeOf(acquire.VertexFormat);
            int colorOffset = MaterialVertexFormat.ColorOffset(acquire.VertexFormat);
            Span<byte> memory = PipelineAccess.Locked<byte>(PipelineAccess.Memory(acquire), pointIndexCount * vertexSize);
            ReadOnlySpan<ushort> pointIndices = edges.PointIndices.Span;
            ReadOnlySpan<Vector> points = edges.Points.Span;
            int edgeCount = SharpEdgeCount(edges);
            int written = 0;
            for (int edge = 0; edge < edgeCount; edge++)
            {
                for (int end = 0; end < 2; end++)
                {
                    Span<byte> vertex = memory[(written * vertexSize)..];
                    MemoryMarshal.Write(vertex, points[pointIndices[edge * 2 + end]]);
                    BinaryPrimitives.WriteUInt32LittleEndian(vertex[colorOffset..], packedColor);
                    written++;
                }
            }
            pipeline.ReleaseVertexBuffer(acquire.VertexBuffer);
            if (written > 0)
            {
                pipeline.DrawVertexBuffer(D3D8Values.PrimitiveLineList, acquire.VertexBuffer, acquire.Offset, (uint)written);
            }
        }
        return true;
    }

    protected override bool SetMaterialOption(int index, in MaterialOption option, in MaterialOptionValue value)
    {
        bool result = base.SetMaterialOption(index, option, value);
        if (index == 0)
        {
            SetColor(value);
            material.Ambient.X = color.X;
            material.Ambient.Y = color.Y;
            material.Ambient.Z = color.Z;
            material.Diffuse.W = color.W;
        }
        return result;
    }
}
