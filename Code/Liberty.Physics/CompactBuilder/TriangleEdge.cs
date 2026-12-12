namespace Liberty.Physics.CompactBuilder;

internal class TriangleEdge
{
	public PolygonPoint StartPoint;

	public Triangle Triangle;
	public TriangleEdge Next;
	public TriangleEdge Previous;
	public TriangleEdge Opposite;

	public TriangleEdge FindOtherSideEdge()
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
