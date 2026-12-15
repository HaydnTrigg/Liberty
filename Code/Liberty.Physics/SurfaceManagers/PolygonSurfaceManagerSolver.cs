using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.SurfaceManagers;

internal struct PolygonSurfaceManagerSolver
{
	public void TraverseCluster(CompactLedgeTreeNode node,
		in FloatPoint visitorPositionObjectSpace,
		float radius,
		BigVectorList<CompactLedge> resultingLedges)
	{
		const float BoxStepSize = CompactLedge.BoundingBoxStepSize;

		FloatPoint centerOffset = default;
		FloatPoint center = default; center.Set(node.Center.Coordinates);

		centerOffset.Subtract(in center, in visitorPositionObjectSpace);
		float checkDistance = radius + node.Radius;

		if (centerOffset.SquaredLength() > checkDistance * checkDistance)
		{
			return;
		}

		float boxScale = BoxStepSize * node.Radius;

		if (MathF.Abs(centerOffset.Coordinates[0]) >= (node.BoxSizes[0] * boxScale + radius))
		{
			return;
		}
		if (MathF.Abs(centerOffset.Coordinates[1]) >= (node.BoxSizes[1] * boxScale + radius))
		{
			return;
		}
		if (MathF.Abs(centerOffset.Coordinates[2]) >= (node.BoxSizes[2] * boxScale + radius))
		{
			return;
		}

		CompactLedge? hull = node.GetCompactHull();
		if (hull != null)
		{
			resultingLedges.Add(hull);
			return;
		}

		if (node.IsTerminal())
		{
			CompactLedge ledge = node.GetCompactLedge();
			if (ledge.GetTriangleCount() == 2)
			{
				CompactTriangle triangle = ledge.GetFirstTriangle();
				float squaredDistance = CompactLedgeSolver.CalculatePointFaceSquaredDistance(ledge, triangle, in visitorPositionObjectSpace);
				if (squaredDistance > radius * radius)
				{
					return;
				}
			}
			resultingLedges.Add(ledge);
			return;
		}
		TraverseCluster(node.LeftSon(), in visitorPositionObjectSpace, radius, resultingLedges);
		TraverseCluster(node.RightSon(), in visitorPositionObjectSpace, radius, resultingLedges);

		return;
	}
}
