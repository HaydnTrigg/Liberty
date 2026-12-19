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
		TriangleCount = triangleCount;
		_triangles = new CompactTriangle[allocatedTriangleCount];
		for (int triangleIndex = 0; triangleIndex < allocatedTriangleCount; triangleIndex++)
		{
			_triangles[triangleIndex] = new CompactTriangle(this, triangleIndex);
		}
	}

	public int TriangleCount { get; }
	public int ClientData { get; internal set; }
	public CompactTriangle FirstTriangle => _triangles[0];
	public CompactLedgeTreeNode LedgeTreeNode => _ledgeTreeNode ?? throw new InvalidOperationException("The ledge is not a hull.");

	public ref FloatPoint GetPoint(int index) => ref _points[_firstPoint + index];
	public CompactTriangle GetTriangle(int index) => _triangles[index];
	public bool IsTerminal() => !_hasChildren;

	internal void SetLedgeTreeNode(CompactLedgeTreeNode node, int nodeOffset)
	{
		_ledgeTreeNode = node;
		ClientData = nodeOffset;
	}
}
