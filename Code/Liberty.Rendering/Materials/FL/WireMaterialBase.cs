using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Liberty.Files.Ini;

namespace Liberty.Rendering.Materials.FL;

public abstract class WireMaterialBase : MaterialBase
{
    public const double MinimumEdgeAngle = 0.1;

    private static readonly MaterialOption[] OptionTable =
    [
        FloatOption(MaterialOptionType.Float4, 0, "Dc", "Color", 1.0f, 0.0f, 1.0f),
    ];

    protected Vector4 color = Vector4.One;

    protected uint color32 = 0xFFFFFFFF;

    private int faceGroup;

    public override uint Flags => MaterialFlags.ApplyPerPrimitive | MaterialFlags.Unknown80;

    protected override MaterialOption[] Options => OptionTable;

    protected override OptionSlot GetOptionSlot(int index) => index == 0 ? new(ref color) : default;

    protected static uint ColorByte(float value) => (byte)CNumbers.LegacyFtol(value * 255.0);

    protected void SetColor(in MaterialOptionValue value)
    {
        color32 = ColorByte(value.Floats.W) << 24 | ColorByte(value.Floats.X) << 16 | ColorByte(value.Floats.Y) << 8 | ColorByte(value.Floats.Z);
        faceGroup = 0;
    }

    protected bool LockEdges(IMeshEdges mesh, [NotNullWhen(true)] out MeshEdges? edges)
    {
        if (!mesh.TryGetEdges(faceGroup, out edges))
        {
            faceGroup = 0;
            if (!mesh.TryGetEdges(0, out edges))
            {
                return false;
            }
        }
        faceGroup++;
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
