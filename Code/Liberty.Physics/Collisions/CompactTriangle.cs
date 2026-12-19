namespace Liberty.Physics.Collisions;

internal sealed class CompactTriangle
{
	private readonly CompactEdge[] _edges = new CompactEdge[3];

	internal CompactTriangle(CompactLedge ledge, int triangleIndex)
	{
		CompactLedge = ledge;
		TriangleIndex = triangleIndex & 0xfff;
		for (int edgeIndex = 0; edgeIndex < 3; edgeIndex++)
		{
			_edges[edgeIndex] = new CompactEdge(this, edgeIndex);
		}
	}

	public CompactLedge CompactLedge { get; }
	public int TriangleIndex { get; }
	public int PierceIndex { get; internal set; }
	public int MaterialIndex { get; internal set; }
	public bool IsVirtual { get; internal set; }
	public CompactEdge FirstEdge => _edges[0];

	public CompactEdge GetEdge(int index) => _edges[index];
}
