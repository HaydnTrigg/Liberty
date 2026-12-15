using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class ThickWireMaterial : WireMaterialBase
{
    public const float EdgeWidth = 0.005f;

    private uint _farSideColor = 0xFFFFFFFF;

    public override string TypeName => "WireMaterial2";

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        SetStates();
        GraphicsResult result = Pipeline.VerifyState();
        if (result != GraphicsResult.Ok)
        {
            Log.Notice($"failed to verify material {Name}");
        }
        return result >= GraphicsResult.Ok;
    }

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (context.Vertices == null || vertexCount == 0 || indexCount == 0 ||
            Services.Instances?.FindMeshEdges(context.Instance) is not IMeshEdges mesh)
        {
            return false;
        }
        if (!LockEdges(mesh, out MeshEdges? edges))
        {
            return true;
        }

        int pointIndexCount = edges.PointIndices.Length;
        if (Pipeline.AcquireVertexBuffer(VertexFormat.Xyz | VertexFormat.Diffuse, (uint)(6 * pointIndexCount), out VertexAcquire acquire) >= GraphicsResult.Ok)
        {
            int vertexSize = MaterialVertexFormat.SizeOf(acquire.VertexFormat);
            int colorOffset = MaterialVertexFormat.ColorOffset(acquire.VertexFormat);
            Span<byte> memory = acquire.Data.Span[..(6 * pointIndexCount * vertexSize)];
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
                Vector start = points[pointIndices[edge * 2]];
                Vector end = points[pointIndices[edge * 2 + 1]];
                foreach (float shift in (ReadOnlySpan<float>)[-EdgeWidth, EdgeWidth])
                {
                    Write(memory, start, PackedColor, 0.0f);
                    Write(memory, end, PackedColor, 0.0f);
                    Write(memory, end, _farSideColor, shift);
                    Write(memory, start, PackedColor, 0.0f);
                    Write(memory, start, _farSideColor, shift);
                    Write(memory, end, _farSideColor, shift);
                }
            }
            Pipeline.ReleaseVertexBuffer(acquire.VertexBuffer);
            if (written > 0)
            {
                Pipeline.DrawVertexBuffer(PrimitiveType.TriangleList, acquire.VertexBuffer, acquire.Offset, (uint)written);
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
            _farSideColor = (((r & ~7u) << 8) | (g & ~7u)) << 5 | (b >> 3);
        }
        return result;
    }

    private void SetStates()
    {
        SetRenderStates(MaterialStates.RenderUnlitAlphaBlend);
        Pipeline.SetTexture(0, 0);
        SetStageStates(0, MaterialStates.StageDisable);
    }
}
