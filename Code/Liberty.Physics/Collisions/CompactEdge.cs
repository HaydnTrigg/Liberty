using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class CompactEdge
{
	private readonly CompactTriangle _triangle;
	private readonly int _edgeIndex;

	private int _startPointIndex;
	private CompactEdge? _opposite;
	private bool _isVirtual;

	internal CompactEdge(CompactTriangle triangle, int edgeIndex)
	{
		_triangle = triangle;
		_edgeIndex = edgeIndex;
	}

	public void SetStartPointIndex(int startPointIndex) { _startPointIndex = startPointIndex & 0xffff; }

	internal void SetOpposite(CompactEdge? opposite) { _opposite = opposite; }

	internal void SetIsVirtual(bool isVirtual) { _isVirtual = isVirtual; }

	public int GetStartPointIndex() { return _startPointIndex; }

	public bool GetIsVirtual() { return _isVirtual; }

	public ref FloatPoint GetStartPoint(CompactLedge ledge)
	{
		return ref ledge.GetPoint(this.GetStartPointIndex());
	}

	public CompactTriangle GetTriangle()
	{
		return _triangle;
	}

	public int GetEdgeIndex()
	{
		return _edgeIndex;
	}

	public CompactEdge GetOpposite()
	{
		return _opposite ?? throw new InvalidOperationException("The edge has no opposite edge.");
	}

	internal CompactEdge? Opposite => _opposite;

	public CompactEdge GetNext()
	{
		return _triangle.GetEdge(_edgeIndex == 2 ? 0 : _edgeIndex + 1);
	}

	public CompactEdge GetPrevious()
	{
		return _triangle.GetEdge(_edgeIndex == 0 ? 2 : _edgeIndex - 1);
	}

	public CompactLedge GetCompactLedge()
	{
		return _triangle.GetCompactLedge();
	}
}
