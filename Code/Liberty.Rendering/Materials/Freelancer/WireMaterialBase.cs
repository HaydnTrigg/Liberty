using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Liberty.Files.Ini;

namespace Liberty.Rendering.Materials.Freelancer;

public abstract class WireMaterialBase : MaterialBase
{
    public const double MinimumEdgeAngle = 0.1;

    private static readonly MaterialOption[] s_optionTable =
    [
        FloatOption(MaterialOptionType.Float4, "Dc", "Color", 1.0f, 0.0f, 1.0f),
    ];

    protected Vector4 Color = Vector4.One;

    protected uint PackedColor = 0xFFFFFFFF;

    private int _faceGroup;

    public override bool IsTranslucent => false;

    public override bool DrawsOpacityPass => false;

    public override bool AppliesPerPrimitive => true;

    protected override MaterialOption[] Options => s_optionTable;

    protected override OptionSlot GetOptionSlot(int index) => index == 0 ? new(ref Color) : default;

    protected static uint ColorByte(float value) => (byte)Numbers.TruncateToInt(value * 255.0);

    protected void SetColor(in MaterialOptionValue value)
    {
        PackedColor = ColorByte(value.Floats.W) << 24 | ColorByte(value.Floats.X) << 16 | ColorByte(value.Floats.Y) << 8 | ColorByte(value.Floats.Z);
        _faceGroup = 0;
    }

    protected bool LockEdges(IMeshEdges mesh, [NotNullWhen(true)] out MeshEdges? edges)
    {
        if (!mesh.TryGetEdges(_faceGroup, out edges))
        {
            _faceGroup = 0;
            if (!mesh.TryGetEdges(0, out edges))
            {
                return false;
            }
        }
        _faceGroup++;
        return edges != null;
    }

    protected static int SharpEdgeCount(MeshEdges edges)
    {
        ReadOnlySpan<float> angles = edges.Angles.Span;
        ReadOnlySpan<ushort> angleIndices = edges.AngleIndices.Span;
        ReadOnlySpan<ushort> pointIndices = edges.PointIndices.Span;
        int points = edges.Points.Length;
        int edge = 0;
        for (; edge < pointIndices.Length / 2; edge++)
        {
            if (edge >= angleIndices.Length || angleIndices[edge] >= angles.Length || pointIndices[edge * 2] >= points || pointIndices[edge * 2 + 1] >= points ||
                angles[angleIndices[edge]] <= MinimumEdgeAngle)
            {
                break;
            }
        }
        return edge;
    }
}
