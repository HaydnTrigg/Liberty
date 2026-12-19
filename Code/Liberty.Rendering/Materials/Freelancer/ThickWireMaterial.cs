using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class ThickWireMaterial : WireMaterialBase
{
    public const float EdgeWidth = 0.005f;

    private uint _farSideColor;

    public override string TypeName => "WireMaterial2";

    protected override bool VerifyStates()
    {
        SetStates();
        bool result = Pipeline.VerifyState();
        if (!result)
        {
            Log.Notice($"failed to verify material {Name}");
        }
        return result;
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (context.Vertices == null || vertexCount == 0 || indexCount == 0 ||
            Services.Instances?.FindMesh(context.Instance) is not IMesh mesh)
        {
            return;
        }
        MeshEdges edges = NextEdges(mesh);
        if (edges == MeshEdges.None)
        {
            return;
        }

        WireVertex[] vertices = WireVertices(6 * edges.PointIndices.Length);
        ReadOnlySpan<ushort> pointIndices = edges.PointIndices.Span;
        ReadOnlySpan<Vector> points = edges.Points.Span;
        int edgeCount = SharpEdgeCount(edges);
        int written = 0;

        void Write(in Vector point, uint vertexColor, float shift) =>
            vertices[written++] = new WireVertex(new Vector(point.X + shift, point.Y + shift, point.Z), vertexColor);

        for (int edge = 0; edge < edgeCount; edge++)
        {
            Vector start = points[pointIndices[edge * 2]];
            Vector end = points[pointIndices[edge * 2 + 1]];
            foreach (float shift in (ReadOnlySpan<float>)[-EdgeWidth, EdgeWidth])
            {
                Write(start, PackedColor, 0.0f);
                Write(end, PackedColor, 0.0f);
                Write(end, _farSideColor, shift);
                Write(start, PackedColor, 0.0f);
                Write(start, _farSideColor, shift);
                Write(end, _farSideColor, shift);
            }
        }
        Pipeline.Draw<WireVertex>(PrimitiveType.TriangleList, WireVertex.Format, vertices, (uint)written);
    }

    protected override void ColorChanged()
    {
        uint r = ColorByte(Color.X);
        uint g = ColorByte(Color.Y);
        uint b = ColorByte(Color.Z);
        _farSideColor = (((r & ~7u) << 8) | (g & ~7u)) << 5 | (b >> 3);
    }

    private void SetStates()
    {
        MaterialStates.Unlit(ref Pipeline.States, true);
        Pipeline.SetTexture(0, PipelineTexture.None);
        MaterialStates.Disable(ref Pipeline.Stage(0));
    }
}
