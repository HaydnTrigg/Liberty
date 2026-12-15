using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class WireMaterial : WireMaterialBase
{
    public override string TypeName => "WireMaterial";

    public override bool Apply(MaterialContext? context)
    {
        Pipeline.SetMaterial(Material);
        SetRenderStates(Color.W < 0.99 ? MaterialStates.RenderUnlitAlphaBlend : MaterialStates.RenderUnlitOpaque);
        Pipeline.SetTexture(0, 0);
        SetStageStates(0, MaterialStates.StageDisable);
        return true;
    }

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (context.Vertices == null || vertexCount == 0 || indexCount == 0 || Services.Instances is not IMaterialInstances instances)
        {
            return false;
        }

        if (instances.FindWireframe(context.Instance) is IWireframe wire)
        {
            if (startVertex == 0)
            {
                using ScopedRenderState lighting = ScopedRenderState.SetLighting(Pipeline, true);
                using ScopedRenderState ambient = ScopedRenderState.SetAmbient(Pipeline, PackedColor);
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
        if (Pipeline.AcquireVertexBuffer(VertexFormat.Xyz | VertexFormat.Diffuse, (uint)pointIndexCount, out VertexAcquire acquire) >= GraphicsResult.Ok)
        {
            int vertexSize = MaterialVertexFormat.SizeOf(acquire.VertexFormat);
            int colorOffset = MaterialVertexFormat.ColorOffset(acquire.VertexFormat);
            Span<byte> memory = acquire.Data.Span[..(pointIndexCount * vertexSize)];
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
                    BinaryPrimitives.WriteUInt32LittleEndian(vertex[colorOffset..], PackedColor);
                    written++;
                }
            }
            Pipeline.ReleaseVertexBuffer(acquire.VertexBuffer);
            if (written > 0)
            {
                Pipeline.DrawVertexBuffer(PrimitiveType.LineList, acquire.VertexBuffer, acquire.Offset, (uint)written);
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
            Material.Ambient.X = Color.X;
            Material.Ambient.Y = Color.Y;
            Material.Ambient.Z = Color.Z;
            Material.Diffuse.W = Color.W;
        }
        return result;
    }
}
