using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class CompactLedge
{
	public const float BoundingBoxStepSize = (1.0f / 250.0f);

	public const int BoundingBoxDirectionCount = 3;

	private readonly FloatPoint[] _points;
	private readonly int _firstPoint;

	private readonly CompactTriangle[] _triangles;
	private readonly int _triangleCount;

	private int _clientData;
	private CompactLedgeTreeNode? _ledgeTreeNode;
	internal bool _hasChildren;

	internal CompactLedge(int triangleCount, FloatPoint[] points, int firstPoint)
		: this(triangleCount, triangleCount, points, firstPoint)
	{
	}

	internal CompactLedge(int triangleCount, int allocatedTriangleCount, FloatPoint[] points, int firstPoint)
	{
		_points = points;
		_firstPoint = firstPoint;
		_triangleCount = triangleCount;
		_triangles = new CompactTriangle[allocatedTriangleCount];
		for (int triangleIndex = 0; triangleIndex < allocatedTriangleCount; triangleIndex++)
		{
			_triangles[triangleIndex] = new CompactTriangle(this, triangleIndex);
		}
	}

	public ref FloatPoint GetPoint(int index) { return ref _points[_firstPoint + index]; }

	internal int GetPointCount() { return _points.Length - _firstPoint; }

	public CompactTriangle GetFirstTriangle() { return _triangles[0]; }

	public CompactTriangle GetTriangle(int index) { return _triangles[index]; }


	public bool IsTerminal() { return !_hasChildren; }

	public CompactLedgeTreeNode GetLedgeTreeNode() { return _ledgeTreeNode ?? throw new InvalidOperationException("The ledge is not a hull."); }

	internal void SetLedgeTreeNode(CompactLedgeTreeNode node, int nodeOffset)
	{
		_ledgeTreeNode = node;
		_clientData = nodeOffset;
	}

	internal void SetClientData(int clientData) { _clientData = clientData; }

	public int GetTriangleCount() { return _triangleCount; }

	public int GetClientData() { return _clientData; }

	internal CompactLedge Clone()
	{
		CompactLedge copy = new CompactLedge(_triangleCount, _triangles.Length, _points.AsSpan(_firstPoint).ToArray(), 0);
		copy._clientData = _clientData;
		copy._ledgeTreeNode = _ledgeTreeNode;
		copy._hasChildren = _hasChildren;
		for (int triangleIndex = 0; triangleIndex < _triangles.Length; triangleIndex++)
		{
			CompactTriangle triangle = _triangles[triangleIndex];
			CompactTriangle copyTriangle = copy._triangles[triangleIndex];
			copyTriangle.SetPierceIndex(triangle.GetPierceIndex());
			copyTriangle.SetMaterialIndex(triangle.GetMaterialIndex());
			copyTriangle.SetIsVirtual(triangle.GetIsVirtual());
			for (int edgeIndex = 0; edgeIndex < 3; edgeIndex++)
			{
				CompactEdge edge = triangle.GetEdge(edgeIndex);
				CompactEdge copyEdge = copyTriangle.GetEdge(edgeIndex);
				copyEdge.SetStartPointIndex(edge.GetStartPointIndex());
				copyEdge.SetIsVirtual(edge.GetIsVirtual());
				CompactEdge? opposite = edge.Opposite;
				copyEdge.SetOpposite(opposite != null ? copy._triangles[opposite.GetTriangle().GetTriangleIndex()].GetEdge(opposite.GetEdgeIndex()) : null);
			}
		}
		return copy;
	}
}
