using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal abstract class RaySolver : IRayHitListener
{
	public const int MaxRayHits = 256;

	public FloatPoint RayStartPoint;

	public FloatPoint RayEndPoint;

	public FloatPoint RayCenterPoint;

	public FloatPoint RayDirection;

	public float RayLength;

	public RaySolverFlags RayFlags;

	public abstract void AddHitObject(RealObject realObject, CompactLedge compactLedge, float hitDistance, ref FloatPoint hitSurfaceDirectionObjectSpace);

	public RaySolver(RaySolverTemplate solverTemplate)
	{
		this.RayDirection.Set(in solverTemplate.RayNormalizedDirection);
		this.RayStartPoint.Set(in solverTemplate.RayStartPoint);

		this.RayLength = solverTemplate.RayLength;
		this.RayFlags = solverTemplate.RayFlags;

		this.RayCenterPoint.Set(in this.RayStartPoint);
		this.RayCenterPoint.AddMultiple(in this.RayDirection, this.RayLength * 0.5f);

		this.RayEndPoint.AddMultiple(in RayStartPoint, in RayDirection, RayLength);
	}

	public bool CheckRayAgainstSphere(in FloatPoint sphereCenterWorldSpace, float sphereRadius)
	{
		FloatPoint centerOffset = default;
		float radiusSum = RayLength * 0.5f + sphereRadius;
		centerOffset.Subtract(in sphereCenterWorldSpace, in RayCenterPoint);

		if (centerOffset.SquaredLength() >= radiusSum * radiusSum)
		{
			return false;
		}

		FloatPoint crossProduct = default;
		crossProduct.CalculateCrossProduct(in RayDirection, in centerOffset);

		float squaredRayDistance = (float)crossProduct.SquaredLength();

		float collisionDistance = sphereRadius;

		if (squaredRayDistance < collisionDistance * collisionDistance) return true;

		return false;
	}

	public bool CheckRayAgainstSquare(float planeDistance, float rayAxisLength, in FloatPoint minCorner,
		in FloatPoint maxCorner, int firstAxis, int secondAxis)
	{
		FixedArray2<short> axes = default;
		axes[0] = (short)firstAxis;
		axes[1] = (short)secondAxis;

		int axisIndex;
		for (axisIndex = 1; axisIndex >= 0; --axisIndex)
		{
			int axis = axes[axisIndex];
			float scaledRayOffset = planeDistance * RayLength * RayDirection.Coordinates[axis];
			if ((scaledRayOffset < (minCorner.Coordinates[axis] - RayStartPoint.Coordinates[axis]) * rayAxisLength) ||
				(scaledRayOffset > (maxCorner.Coordinates[axis] - RayStartPoint.Coordinates[axis]) * rayAxisLength))
			{
				return false;
			}
		}

		return true;
	}

	public bool CheckRayAgainstCube(in FloatPoint leftUpperFrontCorner, in FloatPoint rightLowerBackCorner)
	{
		ClipFlags startPointFlags = 0;
		ClipFlags endPointFlags = 0;

		if (RayStartPoint.Coordinates[0] < leftUpperFrontCorner.Coordinates[0]) startPointFlags = ClipFlags.Left;
		else if (RayStartPoint.Coordinates[0] > rightLowerBackCorner.Coordinates[0]) startPointFlags = ClipFlags.Right;

		if (RayStartPoint.Coordinates[1] < leftUpperFrontCorner.Coordinates[1]) startPointFlags |= ClipFlags.Above;
		else if (RayStartPoint.Coordinates[1] > rightLowerBackCorner.Coordinates[1]) startPointFlags |= ClipFlags.Below;

		if (RayStartPoint.Coordinates[2] < leftUpperFrontCorner.Coordinates[2]) startPointFlags |= ClipFlags.Front;
		else if (RayStartPoint.Coordinates[2] > rightLowerBackCorner.Coordinates[2]) startPointFlags |= ClipFlags.Behind;

		if (startPointFlags == 0) return true;

		if (RayEndPoint.Coordinates[0] < leftUpperFrontCorner.Coordinates[0]) endPointFlags = ClipFlags.Left;
		else if (RayEndPoint.Coordinates[0] > rightLowerBackCorner.Coordinates[0]) endPointFlags = ClipFlags.Right;

		if (RayEndPoint.Coordinates[1] < leftUpperFrontCorner.Coordinates[1]) endPointFlags |= ClipFlags.Above;
		else if (RayEndPoint.Coordinates[1] > rightLowerBackCorner.Coordinates[1]) endPointFlags |= ClipFlags.Below;

		if (RayEndPoint.Coordinates[2] < leftUpperFrontCorner.Coordinates[2]) endPointFlags |= ClipFlags.Front;
		else if (RayEndPoint.Coordinates[2] > rightLowerBackCorner.Coordinates[2]) endPointFlags |= ClipFlags.Behind;

		if (endPointFlags == 0) return true;

		if ((startPointFlags & endPointFlags) != 0)
		{
			return false;
		}

		if ((startPointFlags & ClipFlags.Front) != 0 && (endPointFlags & ClipFlags.Front) == 0)
		{
			float planeDistance = leftUpperFrontCorner.Coordinates[2] - RayStartPoint.Coordinates[2];
			float rayAxisLength = RayEndPoint.Coordinates[2] - RayStartPoint.Coordinates[2];
			FloatPoint squareMaxCorner = new FloatPoint(rightLowerBackCorner.Coordinates[0], rightLowerBackCorner.Coordinates[1], leftUpperFrontCorner.Coordinates[2]);
			bool hit = CheckRayAgainstSquare(planeDistance, rayAxisLength, in leftUpperFrontCorner, in squareMaxCorner, 0, 1);
			if (hit) return true;
		}
		if ((startPointFlags & ClipFlags.Right) != 0 && (endPointFlags & ClipFlags.Right) == 0)
		{
			float planeDistance = RayStartPoint.Coordinates[0] - rightLowerBackCorner.Coordinates[0];
			float rayAxisLength = RayStartPoint.Coordinates[0] - RayEndPoint.Coordinates[0];
			FloatPoint squareMinCorner = new FloatPoint(rightLowerBackCorner.Coordinates[0], leftUpperFrontCorner.Coordinates[1], leftUpperFrontCorner.Coordinates[2]);
			bool hit = CheckRayAgainstSquare(planeDistance, rayAxisLength, in squareMinCorner, in rightLowerBackCorner, 1, 2);
			if (hit) return true;
		}
		if ((startPointFlags & ClipFlags.Behind) != 0 && (endPointFlags & ClipFlags.Behind) == 0)
		{
			float planeDistance = RayStartPoint.Coordinates[2] - rightLowerBackCorner.Coordinates[2];
			float rayAxisLength = RayStartPoint.Coordinates[2] - RayEndPoint.Coordinates[2];
			FloatPoint squareMinCorner = new FloatPoint(leftUpperFrontCorner.Coordinates[0], leftUpperFrontCorner.Coordinates[1], rightLowerBackCorner.Coordinates[2]);
			bool hit = CheckRayAgainstSquare(planeDistance, rayAxisLength, in squareMinCorner, in rightLowerBackCorner, 0, 1);
			if (hit) return true;
		}
		if ((startPointFlags & ClipFlags.Left) != 0 && (endPointFlags & ClipFlags.Left) == 0)
		{
			float planeDistance = leftUpperFrontCorner.Coordinates[0] - RayStartPoint.Coordinates[0];
			float rayAxisLength = RayEndPoint.Coordinates[0] - RayStartPoint.Coordinates[0];
			FloatPoint squareMaxCorner = new FloatPoint(leftUpperFrontCorner.Coordinates[0], rightLowerBackCorner.Coordinates[1], rightLowerBackCorner.Coordinates[2]);
			bool hit = CheckRayAgainstSquare(planeDistance, rayAxisLength, in leftUpperFrontCorner, in squareMaxCorner, 1, 2);
			if (hit) return true;
		}
		if ((startPointFlags & ClipFlags.Above) != 0 && (endPointFlags & ClipFlags.Above) == 0)
		{
			float planeDistance = leftUpperFrontCorner.Coordinates[1] - RayStartPoint.Coordinates[1];
			float rayAxisLength = RayEndPoint.Coordinates[1] - RayStartPoint.Coordinates[1];
			FloatPoint squareMaxCorner = new FloatPoint(rightLowerBackCorner.Coordinates[0], leftUpperFrontCorner.Coordinates[1], rightLowerBackCorner.Coordinates[2]);
			bool hit = CheckRayAgainstSquare(planeDistance, rayAxisLength, in leftUpperFrontCorner, in squareMaxCorner, 0, 2);
			if (hit) return true;
		}
		if ((startPointFlags & ClipFlags.Below) != 0 && (endPointFlags & ClipFlags.Below) == 0)
		{
			float planeDistance = RayStartPoint.Coordinates[1] - rightLowerBackCorner.Coordinates[1];
			float rayAxisLength = RayStartPoint.Coordinates[1] - RayEndPoint.Coordinates[1];
			FloatPoint squareMinCorner = new FloatPoint(leftUpperFrontCorner.Coordinates[0], rightLowerBackCorner.Coordinates[1], leftUpperFrontCorner.Coordinates[2]);
			bool hit = CheckRayAgainstSquare(planeDistance, rayAxisLength, in squareMinCorner, in rightLowerBackCorner, 0, 2);
			if (hit) return true;
		}

		return false;
	}

	public void CheckRayAgainstBall(Ball ball)
	{
		ObjectCache objectCache = ball.GetCacheObjectNoLock();
		FloatPoint centerWorldSpace = default;
		centerWorldSpace.Set(in objectCache.WorldFromObject.GetPosition());

		float squaredSphereRadius = ball.GetRadius() * ball.GetRadius();
		float squaredStartDistance = RayStartPoint.SquaredDistanceTo(in centerWorldSpace);
		if (squaredStartDistance < squaredSphereRadius)
		{
			return;
		}

		FloatPoint quadraticCoefficients = default;
		FloatPoint startOffset = default;
		startOffset.Subtract(in RayStartPoint, in centerWorldSpace);

		quadraticCoefficients.Coordinates[0] = 1.0f;
		quadraticCoefficients.Coordinates[1] = 2.0f * startOffset.DotProduct(in RayDirection);
		quadraticCoefficients.Coordinates[2] = squaredStartDistance - squaredSphereRadius;

		FloatPoint solution = default;
		solution.SolveQuadraticEquationAccurate(in quadraticCoefficients);
		if (solution.Coordinates[0] < 0.0f) return;
		float hitDistance = (float)solution.Coordinates[1];
		if (hitDistance < 0.0f)
		{
			hitDistance = (float)solution.Coordinates[2];
			if (hitDistance < 0.0f) return;
		}

		FloatPoint surfaceHitPoint = default;
		surfaceHitPoint.AddMultiple(in RayStartPoint, in RayDirection, hitDistance);
		FloatPoint hitSurfaceNormal = default;
		hitSurfaceNormal.Subtract(in surfaceHitPoint, in centerWorldSpace);
		if (hitSurfaceNormal.Normalize() != ResultCode.Success)
		{
			hitSurfaceNormal.Set(1.0f, 0.0f, 0.0f);
		}

		AddHitObject(ball, null, hitDistance, ref hitSurfaceNormal);
	}

	public void CheckRayAgainstObject(RealObject realObject)
	{
		if (realObject != null)
		{
			if ((RayFlags & RaySolverFlags.IgnorePhantoms) != 0)
			{
				if (realObject.GetControllerPhantom() != null)
					return;
			}
			if ((RayFlags & RaySolverFlags.IgnoreMovingObjects) != 0)
			{
				if (!realObject.GetMovementState().IsStatic())
					return;
			}
			if ((RayFlags & RaySolverFlags.IgnoreStaticObjects) != 0)
			{
				if (realObject.GetMovementState().IsStatic())
					return;
			}
		}

		ObjectType type = realObject.GetObjectType();
		switch (type)
		{
			case ObjectType.Ball:
				{
					Ball ball = realObject.ToBall();
					this.CheckRayAgainstBall(ball);
					break;
				}
			case ObjectType.Polygon:
				{
					Polygon polygon = realObject.ToPolygon();
					SurfaceManager surfaceManager = polygon.GetSurfaceManager();
					surfaceManager.InsertAllLedgesHittingRay(this, polygon);
					break;
				}
			default:
				break;
		}
	}

	public void CheckRayAgainstNode(OctreeNode node, OctreeManager octreeManager)
	{
		FloatPoint leftUpperFrontCorner = default, rightLowerBackCorner = default;
		float cubeSize = 0;
		octreeManager.GetLeftUpperFrontCornerWorldSpace(node, ref leftUpperFrontCorner, ref cubeSize);
		rightLowerBackCorner.Set(leftUpperFrontCorner.Coordinates[0] + cubeSize, leftUpperFrontCorner.Coordinates[1] + cubeSize, leftUpperFrontCorner.Coordinates[2] + cubeSize);
		bool rayHitsCube = this.CheckRayAgainstCube(in leftUpperFrontCorner, in rightLowerBackCorner);
		if (!rayHitsCube) return;

		{
			int elementIndex;
			for (elementIndex = node.Elements.Count() - 1; elementIndex >= 0; --elementIndex)
			{
				OctreeElement element = node.Elements.ElementAt(elementIndex);

				Core core = element.RealObject.GetCore();
				FloatPoint objectCenter = default; objectCenter.Set(in core.GetPositionPsi());

				bool rayHitsSphere = CheckRayAgainstSphere(in objectCenter, core.UpperLimitRadius);
				if (rayHitsSphere)
				{
					this.CheckRayAgainstObject(element.RealObject);
				}
			}
		}

		{
			int childIndex;
			for (childIndex = node.Children.Count() - 1; childIndex >= 0; --childIndex)
			{
				OctreeNode childNode = node.Children.ElementAt(childIndex);
				this.CheckRayAgainstNode(childNode, octreeManager);
			}
		}
	}

	public void CheckRayAgainstAllObjectsInSimulation(PhysicsEnvironment environment)
	{
		OctreeManager octreeManager = environment.GetOctreeManager();
		if (octreeManager == null || octreeManager._root == null) return;

		OctreeNode rootNode = octreeManager._root;

		CheckRayAgainstNode(rootNode, octreeManager);
	}
}
