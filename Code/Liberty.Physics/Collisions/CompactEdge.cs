using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class CompactEdge
{
	private CompactEdge? _opposite;

	internal CompactEdge(CompactTriangle triangle, int edgeIndex)
	{
		Triangle = triangle;
		EdgeIndex = edgeIndex;
	}

	public CompactTriangle Triangle { get; }
	public int EdgeIndex { get; }
	public int StartPointIndex { get; internal set; }
	public bool IsVirtual { get; internal set; }

	public CompactEdge Opposite
	{
		get => _opposite ?? throw new InvalidOperationException("The edge has no opposite edge.");
		internal set => _opposite = value;
	}

	public CompactEdge Next => Triangle.GetEdge(EdgeIndex == 2 ? 0 : EdgeIndex + 1);
	public CompactEdge Previous => Triangle.GetEdge(EdgeIndex == 0 ? 2 : EdgeIndex - 1);
	public CompactLedge CompactLedge => Triangle.CompactLedge;

	public ref FloatPoint GetStartPoint(CompactLedge ledge) => ref ledge.GetPoint(StartPointIndex);
}
