using System;

namespace Liberty.Physics.CompactBuilder;

internal class TriangleEdge
{
	public readonly PolygonPoint StartPoint;

	public readonly Triangle Triangle;

	public TriangleEdge(Triangle triangle, PolygonPoint startPoint)
	{
		Triangle = triangle;
		StartPoint = startPoint;
	}
	public TriangleEdge Next
	{
		get => _next ?? throw new InvalidOperationException("The edge is not linked.");
		set => _next = value;
	}
	private TriangleEdge? _next;
	public TriangleEdge Previous
	{
		get => _previous ?? throw new InvalidOperationException("The edge is not linked.");
		set => _previous = value;
	}
	private TriangleEdge? _previous;
	public TriangleEdge? Opposite;

	public TriangleEdge? FindOtherSideEdge()
	{
		int remainingEdges;
		if (this.Triangle.OtherSide == null) return null;
		int edgeIndex = 0;
		for (remainingEdges = 2; remainingEdges >= 0; remainingEdges--)
		{
			if (this.Triangle.OtherSide.Edges[edgeIndex].Next.StartPoint == this.StartPoint) return this.Triangle.OtherSide.Edges[edgeIndex];
			edgeIndex++;
		}
		return null;
	}
}
