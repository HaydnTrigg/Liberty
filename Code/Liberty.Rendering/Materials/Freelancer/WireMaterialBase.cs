using System;
using System.Numerics;
using Liberty.Files.Ini;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Materials.Freelancer;

public abstract class WireMaterialBase : MaterialBase
{
    public const double MinimumEdgeAngle = 0.1;

    protected uint PackedColor;

    private int _faceGroup;

    private static WireVertex[] s_vertices = [];

    protected WireMaterialBase() => Color = Vector4.One;

    public override bool IsTranslucent => false;

    public override bool DrawsOpacityPass => false;

    public override bool AppliesPerPrimitive => true;

    public Vector4 Color
    {
        get;
        set
        {
            field = value;
            PackedColor = ColorByte(value.W) << 24 | ColorByte(value.X) << 16 | ColorByte(value.Y) << 8 | ColorByte(value.Z);
            _faceGroup = 0;
            ColorChanged();
        }
    }

    protected virtual void ColorChanged()
    {
    }

    protected override void Load(MaterialReader reader)
    {
        Vector4 color = Color;
        if (reader.Color4("Dc", ref color))
        {
            Material.Ambient = Material.Diffuse;
            Color = color;
        }
    }

    private protected static WireVertex[] WireVertices(int count) => s_vertices.Length >= count ? s_vertices : s_vertices = new WireVertex[count];

    protected static uint ColorByte(float value) => (byte)Numbers.TruncateToInt(value * 255.0);

    protected MeshEdges NextEdges(IMesh mesh)
    {
        if (_faceGroup >= mesh.FaceGroupCount)
        {
            _faceGroup = 0;
        }
        return _faceGroup < mesh.FaceGroupCount ? mesh.FaceGroup(_faceGroup++).Edges : MeshEdges.None;
    }

    protected static int SharpEdgeCount(MeshEdges edges)
    {
        ReadOnlySpan<float> angles = edges.Angles.Span;
        ReadOnlySpan<ushort> pointIndices = edges.PointIndices.Span;
        int points = edges.Points.Length;
        int edge = 0;
        for (; edge < pointIndices.Length / 2; edge++)
        {
            if (edge >= angles.Length || pointIndices[edge * 2] >= points || pointIndices[edge * 2 + 1] >= points || angles[edge] <= MinimumEdgeAngle)
            {
                break;
            }
        }
        return edge;
    }
}
