namespace Liberty.Physics.Collisions;

internal sealed class CompactTriangle
{
	private readonly CompactLedge _ledge;

	private readonly int _triangleIndex;
	private int _pierceIndex;
	private int _materialIndex;
	private bool _isVirtual;

	private readonly CompactEdge[] _edges = new CompactEdge[3];

	internal CompactTriangle(CompactLedge ledge, int triangleIndex)
	{
		_ledge = ledge;
		_triangleIndex = triangleIndex & 0xfff;
		for (int edgeIndex = 0; edgeIndex < 3; edgeIndex++)
		{
			_edges[edgeIndex] = new CompactEdge(this, edgeIndex);
		}
	}

	public void SetPierceIndex(int pierceIndex) { _pierceIndex = pierceIndex & 0xfff; }

	public void SetMaterialIndex(int materialIndex) { _materialIndex = materialIndex & 0x7f; }

	internal void SetIsVirtual(bool isVirtual) { _isVirtual = isVirtual; }

	public int GetTriangleIndex() { return _triangleIndex; }

	public int GetPierceIndex() { return _pierceIndex; }

	public int GetMaterialIndex() { return _materialIndex; }

	public bool GetIsVirtual() { return _isVirtual; }

	public CompactEdge GetFirstEdge() { return _edges[0]; }

	public CompactEdge GetEdge(int index) { return _edges[index]; }

	public CompactLedge GetCompactLedge()
	{
		return _ledge;
	}

	public CompactTriangle GetNextTriangle() { return _ledge.GetTriangle(_triangleIndex + 1); }
}
