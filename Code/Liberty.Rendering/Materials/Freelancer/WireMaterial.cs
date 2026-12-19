using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class WireMaterial : WireMaterialBase
{
    public override string TypeName => "WireMaterial";

    public override void Apply(MaterialContext? context)
    {
        Pipeline.SetMaterial(Material);
        MaterialStates.Unlit(ref Pipeline.States, Color.W < 0.99);
        Pipeline.SetTexture(0, PipelineTexture.None);
        MaterialStates.Disable(ref Pipeline.Stage(0));
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (context.Vertices == null || vertexCount == 0 || indexCount == 0 || Services.Instances is not Appearance.AppearanceRenderer instances)
        {
            return;
        }

        if (instances.FindWireframe(context.Instance) is VMeshWireframe wire)
        {
            if (startVertex == 0)
            {
                using ScopedState<bool> lighting = new(ref Pipeline.States.Lighting, true);
                using ScopedState<uint> ambient = new(ref Pipeline.States.Ambient, PackedColor);
                wire.Draw();
            }
            return;
        }

        if (instances.FindMesh(context.Instance) is not IMesh mesh)
        {
            return;
        }
        MeshEdges edges = NextEdges(mesh);
        if (edges == MeshEdges.None)
        {
            return;
        }

        WireVertex[] vertices = WireVertices(edges.PointIndices.Length);
        ReadOnlySpan<ushort> pointIndices = edges.PointIndices.Span;
        ReadOnlySpan<Vector> points = edges.Points.Span;
        int edgeCount = SharpEdgeCount(edges);
        for (int edge = 0; edge < edgeCount; edge++)
        {
            vertices[edge * 2] = new WireVertex(points[pointIndices[edge * 2]], PackedColor);
            vertices[edge * 2 + 1] = new WireVertex(points[pointIndices[edge * 2 + 1]], PackedColor);
        }
        Pipeline.Draw<WireVertex>(PrimitiveType.LineList, WireVertex.Format, vertices, (uint)(edgeCount * 2));
    }

    protected override void ColorChanged()
    {
        Material.Ambient = Material.Diffuse with { X = Color.X, Y = Color.Y, Z = Color.Z };
        Material.Diffuse.W = Color.W;
    }
}
