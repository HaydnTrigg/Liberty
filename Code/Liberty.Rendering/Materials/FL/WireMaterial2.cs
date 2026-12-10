using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Interop;

namespace Liberty.Rendering.Materials.FL;

public sealed class WireMaterial2 : WireMaterialBase
{
    public const float EdgeWidth = 0.005f;

    private uint farSideColor = 0xFFFFFFFF;

    public override string TypeName => "WireMaterial2";

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        SetStates();
        GraphicsResult result = pipeline.VerifyState();
        if (result != GraphicsResult.Ok)
        {
            Log.Notice($"failed to verify material {Name}");
        }
        return result >= GraphicsResult.Ok;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, uint flags)
    {
        if (context.Vertices == null || vertexCount == 0 || indexCount == 0 ||
            services.Instances?.FindMeshEdges(context.Instance) is not IMeshEdges mesh)
        {
            return false;
        }
        if (!LockEdges(mesh, out MeshEdges? edges))
        {
            return true;
        }

        int pointIndexCount = edges.PointIndices.Length;
        if (pipeline.AcquireVertexBuffer(VertexFormat.Xyz | VertexFormat.Diffuse, (uint)(6 * pointIndexCount), out VertexAcquire acquire) >= GraphicsResult.Ok)
        {
            int vertexSize = MaterialVertexFormat.SizeOf(acquire.VertexFormat);
            int colorOffset = MaterialVertexFormat.ColorOffset(acquire.VertexFormat);
            Span<byte> memory = PipelineAccess.Locked<byte>(PipelineAccess.Memory(acquire), 6 * pointIndexCount * vertexSize);
            ReadOnlySpan<ushort> pointIndices = edges.PointIndices.Span;
            ReadOnlySpan<Vector> points = edges.Points.Span;
            int edgeCount = SharpEdgeCount(edges);
            int written = 0;

            void Write(Span<byte> buffer, in Vector point, uint vertexColor, float shift)
            {
                Span<byte> vertex = buffer[(written * vertexSize)..];
                MemoryMarshal.Write(vertex, new Vector(point.X + shift, point.Y + shift, point.Z));
                BinaryPrimitives.WriteUInt32LittleEndian(vertex[colorOffset..], vertexColor);
                written++;
            }

            for (int edge = 0; edge < edgeCount; edge++)
            {
                Vector p0 = points[pointIndices[edge * 2]];
                Vector p1 = points[pointIndices[edge * 2 + 1]];
                foreach (float shift in (ReadOnlySpan<float>)[-EdgeWidth, EdgeWidth])
                {
                    Write(memory, p0, packedColor, 0.0f);
                    Write(memory, p1, packedColor, 0.0f);
                    Write(memory, p1, farSideColor, shift);
                    Write(memory, p0, packedColor, 0.0f);
                    Write(memory, p0, farSideColor, shift);
                    Write(memory, p1, farSideColor, shift);
                }
            }
            pipeline.ReleaseVertexBuffer(acquire.VertexBuffer);
            if (written > 0)
            {
                pipeline.DrawVertexBuffer(D3D8Values.PrimitiveTriangleList, acquire.VertexBuffer, acquire.Offset, (uint)written);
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
            uint r = ColorByte(value.Floats.X);
            uint g = ColorByte(value.Floats.Y);
            uint b = ColorByte(value.Floats.Z);
            farSideColor = (((r & ~7u) << 8) | (g & ~7u)) << 5 | (b >> 3);
        }
        return result;
    }

    private void SetStates()
    {
        SetRenderStates(MaterialStates.RenderUnlitAlphaBlend);
        pipeline.SetTexture(0, 0);
        SetStageStates(0, MaterialStates.StageDisable);
    }
}
