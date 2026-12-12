using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.SurfaceManagers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class SphereSolver
{
	public SphereSolver() {; }

	public ObjectList128 IntrudingObjects = new ObjectList128();

	public FloatPoint Center;

	public float Radius;

	public int MaxTraversalDepth;

	private OctreeManager _treeManager;

	internal static bool AabbOverlapsAabb(ref FloatPoint firstHalfExtents,
		ref FloatPoint firstCenter,
		ref FloatPoint secondHalfExtents,
		ref FloatPoint secondCenter)
	{
		if (MathF.Abs(firstCenter.Coordinates[0] - secondCenter.Coordinates[0]) > (firstHalfExtents.Coordinates[0] + secondHalfExtents.Coordinates[0]))
			return false;

		if (MathF.Abs(firstCenter.Coordinates[1] - secondCenter.Coordinates[1]) > (firstHalfExtents.Coordinates[1] + secondHalfExtents.Coordinates[1]))
			return false;

		if (MathF.Abs(firstCenter.Coordinates[2] - secondCenter.Coordinates[2]) > (firstHalfExtents.Coordinates[2] + secondHalfExtents.Coordinates[2]))
			return false;

		return true;
	}

	internal static bool SphereOverlapsSphere(ref FloatPoint firstCenter,
		float firstRadius,
		in FloatPoint secondCenter,
		float secondRadius)
	{
		FloatPoint centerOffset = default;
		centerOffset.Subtract(in firstCenter, in secondCenter);

		float squaredCenterDistance = centerOffset.SquaredLength();

		if (squaredCenterDistance > (firstRadius + secondRadius) * (firstRadius + secondRadius))
			return false;
		else
			return true;
	}

	internal static bool s_foundValidSphereNode = false;

	internal static void SphereAgainstLedgeTreeNode(CompactLedgeTreeNode node, ref FloatPoint queryCenter, float queryRadius, int currentDepth, int maxDepth)
	{
		FloatPoint nodeCenter = new FloatPoint(node.Center.Coordinates[0], node.Center.Coordinates[1], node.Center.Coordinates[2]);
		float nodeRadius = node.Radius;

		if (SphereOverlapsSphere(ref queryCenter, queryRadius, in nodeCenter, nodeRadius))
		{
			if (currentDepth < maxDepth && !node.IsTerminal())
			{
				SphereAgainstLedgeTreeNode(node.LeftSon(), ref queryCenter, queryRadius, currentDepth + 1, maxDepth);
				SphereAgainstLedgeTreeNode(node.RightSon(), ref queryCenter, queryRadius, currentDepth + 1, maxDepth);
			}
			else
			{
				s_foundValidSphereNode = true;
			}
		}

		return;
	}

	internal static bool SphereAgainstObject(RealObject realObject, ref FloatPoint queryCenter, float queryRadius, int maxDepth)
	{
		s_foundValidSphereNode = false;

		if (realObject.GetObjectType() == ObjectType.Polygon)
		{
			CompactSurface surface = ((PolygonSurfaceManager)realObject.GetSurfaceManager()).GetCompactSurface();
			CompactLedgeTreeNode rootNode = surface.GetCompactLedgeTreeRoot();

			SphereAgainstLedgeTreeNode(rootNode, ref queryCenter, queryRadius, 0, maxDepth);

			return s_foundValidSphereNode;
		}
		else if (realObject.GetObjectType() == ObjectType.Ball)
		{
			return SphereOverlapsSphere(ref queryCenter, queryRadius, in realObject.GetCore().GetPositionPsi(), realObject.GetCore().UpperLimitRadius);
		}

		return false;
	}

	public void CheckSphereAgainstEnvironment(in SphereSolverTemplate sphereTemplate, PhysicsEnvironment environment)
	{
		Center.Set(in sphereTemplate.Center);
		Radius = sphereTemplate.Radius;
		MaxTraversalDepth = sphereTemplate.MaxTraversalDepth;

		_treeManager = environment.GetOctreeManager();
		OctreeNode root = _treeManager._root;

		FloatPoint sphereHalfExtents = default, sphereBoxCenter = default;

		sphereHalfExtents.Set(Radius, Radius, Radius);
		sphereBoxCenter.Set(Center.Coordinates[0], Center.Coordinates[1], Center.Coordinates[2]);

		RecursivelyCollectIntrudingObjects(root, ref sphereHalfExtents, ref sphereBoxCenter);
		return;
	}

	private void RecursivelyCollectIntrudingObjects(OctreeNode node, ref FloatPoint queryHalfExtents, ref FloatPoint queryBoxCenter)
	{
		FloatPoint nodeCorner = default, nodeHalfExtents = default, nodeCenter = default;
		float nodeSize = 0;

		_treeManager.GetLeftUpperFrontCornerWorldSpace(node, ref nodeCorner, ref nodeSize);
		nodeHalfExtents.Set(nodeSize / 2.0f, nodeSize / 2.0f, nodeSize / 2.0f);
		nodeCenter.Set(nodeCorner.Coordinates[0] + (nodeSize / 2.0f), nodeCorner.Coordinates[1] + (nodeSize / 2.0f), nodeCorner.Coordinates[2] + (nodeSize / 2.0f));

		{
			if (AabbOverlapsAabb(ref nodeHalfExtents, ref nodeCenter, ref queryHalfExtents, ref queryBoxCenter))
			{
				for (int elementIndex = 0; elementIndex < node.Elements.Count(); elementIndex++)
				{
					RealObject queryObject = node.Elements.ElementAt(elementIndex).RealObject;

					ref readonly FloatPoint objectCenter = ref queryObject.GetCore().GetPositionPsi();
					float objectRadius = queryObject.GetCore().UpperLimitRadius;

					if (SphereOverlapsSphere(ref Center, Radius, in objectCenter, objectRadius))
					{
						FloatPoint queryCenterObjectSpace = default;

						ObjectCache objectCache = queryObject.GetCacheObject();
						objectCache.TransformPositionToObjectCoords(in Center, ref queryCenterObjectSpace);

						if (SphereAgainstObject(queryObject, ref queryCenterObjectSpace, Radius, MaxTraversalDepth))
						{
							IntrudingObjects.Add(queryObject);
						}

						objectCache.RemoveReference();
					}
				}

				{
					for (int childIndex = 0; childIndex < node.Children.Count(); childIndex++)
					{
						RecursivelyCollectIntrudingObjects(node.Children.ElementAt(childIndex), ref queryHalfExtents, ref queryBoxCenter);
					}
				}
			}
		}

		return;
	}
}
