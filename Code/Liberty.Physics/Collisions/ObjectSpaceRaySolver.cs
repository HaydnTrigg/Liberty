using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Liberty.Physics.Simulation;
using Liberty.Physics.SurfaceManagers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class ObjectSpaceRaySolver
{
	protected FloatPoint RayStartPoint;

	protected FloatPoint RayCenterPoint;

	protected FloatPoint RayEndPoint;

	protected FloatPoint RayDirection;

	protected RaySolver HitListener;

	protected RealObject TargetObject;

	protected float RayLength;

	protected bool CheckRayAgainstSphereObjectSpace(in FloatPoint sphereCenterObjectSpace, float sphereRadius)
	{
		FloatPoint centerOffset = default;
		float squaredRadiusSum = RayLength * 0.5f + sphereRadius;
		float squaredSphereRadius = sphereRadius * sphereRadius;
		squaredRadiusSum *= squaredRadiusSum;
		centerOffset.Subtract(in sphereCenterObjectSpace, in RayCenterPoint);
		float squaredCenterDistance = centerOffset.SquaredLength();
		if (squaredCenterDistance >= squaredRadiusSum)
		{
			return false;
		}
		if (squaredCenterDistance < squaredSphereRadius)
		{
			return true;
		}

		FloatPoint crossProduct = default;
		crossProduct.CalculateCrossProduct(in RayDirection, in centerOffset);

		float squaredRayDistance = (float)crossProduct.SquaredLength();

		float collisionDistance = sphereRadius;

		if ((collisionDistance * collisionDistance - squaredRayDistance) >= -0.01f)
		{
			return true;
		}

		return false;
	}

	public virtual bool CheckRayAgainstCompactLedgeObjectSpace(CompactLedge ledgeToCompare)
	{
		int triangleCount = ledgeToCompare.TriangleCount;

		if (triangleCount == 2)
		{
			CompactTriangle firstTriangle = ledgeToCompare.FirstTriangle;
			CompactEdge firstEdge = firstTriangle.FirstEdge;

			FloatPoint hesseNormalObjectSpace = default;
			CompactLedgeSolver.CalculateObjectHesseNotNormalized(firstEdge, ledgeToCompare, ref hesseNormalObjectSpace);

			ref readonly FloatPoint planePoint = ref CompactLedgeSolver.GetObjectCoordinates(firstEdge, ledgeToCompare);

			float planeOffset = hesseNormalObjectSpace.DotProduct(in planePoint);
			float startHeight = RayStartPoint.DotProduct(in hesseNormalObjectSpace) - planeOffset;
			float endHeight = RayEndPoint.DotProduct(in hesseNormalObjectSpace) - planeOffset;

			if (startHeight * endHeight >= 0)
			{
				return false;
			}

			float hitFraction = startHeight / (startHeight - endHeight);
			FloatPoint intersectionPoint = default; intersectionPoint.SetInterpolate(in RayStartPoint, in RayEndPoint, hitFraction);

			UnscaledQrResult qrResult = default;
			CompactLedgeSolver.CalculateUnscaledQrValuesInTriangleSpace(ledgeToCompare, firstEdge, in intersectionPoint, ref qrResult);

			if (qrResult.IsOutside())
			{
				return false;
			}

			if (startHeight < 0) hesseNormalObjectSpace.Multiply(-1);
			hesseNormalObjectSpace.Normalize();
			HitListener.AddHitObject(TargetObject, ledgeToCompare, hitFraction * RayLength, ref hesseNormalObjectSpace);
			return true;
		}

		FloatPoint rayStart = default;
		FloatPoint rayDirectionObjectSpace = default;

		rayStart.Set(in RayStartPoint);
		rayDirectionObjectSpace.Set(in RayDirection);

		CompactEdge? startEdge = null;
		int triangleIndex;
		for (triangleIndex = 0; triangleIndex < triangleCount; triangleIndex++)
		{
			CompactTriangle triangle = ledgeToCompare.GetTriangle(triangleIndex);
			CompactEdge triangleEdge = triangle.FirstEdge;
			FloatPoint hesseNormalObjectSpace = default;
			CompactLedgeSolver.CalculateObjectHesseNotNormalized(triangleEdge, ledgeToCompare, ref hesseNormalObjectSpace);

			float directionDot = hesseNormalObjectSpace.DotProduct(in rayDirectionObjectSpace);

			if (directionDot > -NumericLimits.DoubleResolution)
			{
				continue;
			}

			ref readonly FloatPoint planePoint = ref CompactLedgeSolver.GetObjectCoordinates(triangleEdge, ledgeToCompare);
			float planeOffset = hesseNormalObjectSpace.DotProduct(in planePoint);
			float startHeight = RayStartPoint.DotProduct(in hesseNormalObjectSpace) - planeOffset;
			if (startHeight > 0)
			{
				float endHeight = RayEndPoint.DotProduct(in hesseNormalObjectSpace) - planeOffset;
				if (endHeight > 0) return false;
				startEdge = triangleEdge;
				break;
			}
		}

		if (startEdge == null)
		{
			return false;
		}

		CompactEdge edge = startEdge;
		int remainingTriangles = ledgeToCompare.TriangleCount;
		for (; --remainingTriangles >= 0;)
		{
			FloatPoint hesseNormalObjectSpace = default;
			CompactLedgeSolver.CalculateObjectHesseNotNormalized(edge, ledgeToCompare, ref hesseNormalObjectSpace);

			float directionDot = hesseNormalObjectSpace.DotProduct(in rayDirectionObjectSpace);
			if (directionDot > -NumericLimits.DoubleResolution)
			{
				return false;
			}
			ref readonly FloatPoint planePoint = ref CompactLedgeSolver.GetObjectCoordinates(edge, ledgeToCompare);

			float planeOffset = hesseNormalObjectSpace.DotProduct(in planePoint);
			float startHeight = RayStartPoint.DotProduct(in hesseNormalObjectSpace) - planeOffset;
			float endHeight = RayEndPoint.DotProduct(in hesseNormalObjectSpace) - planeOffset;

			if (startHeight * endHeight >= 0)
			{
				return false;
			}

			float hitDistance = startHeight / (startHeight - endHeight);
			FloatPoint intersectionPoint = default; intersectionPoint.SetInterpolate(in RayStartPoint, in RayEndPoint, hitDistance);

			UnscaledQrResult qrResult = default;
			CompactLedgeSolver.CalculateUnscaledQrValuesInTriangleSpace(ledgeToCompare, edge, in intersectionPoint, ref qrResult);

			bool moved = false;
			CompactEdge candidateEdge;
			int edgeIndex;
			for (candidateEdge = edge, edgeIndex = 0; edgeIndex < 3; candidateEdge = candidateEdge.Next, edgeIndex++)
			{
				if (qrResult.Checks[edgeIndex] > 0.0f) continue;
				edge = candidateEdge.Opposite;
				moved = true;
				break;
			}
			if (moved)
			{
				continue;
			}

			hitDistance *= RayLength;
			hesseNormalObjectSpace.Normalize();
			HitListener.AddHitObject(TargetObject, ledgeToCompare, hitDistance, ref hesseNormalObjectSpace);
			return true;
		}

		return false;
	}

	public void CheckRayAgainstLedgeTreeNodeObjectSpace(CompactLedgeTreeNode node)
	{
		FloatPoint center = default; center.Set(node.Center.Coordinates);
		bool rayHitsSphere = this.CheckRayAgainstSphereObjectSpace(in center, node.Radius);
		if (!rayHitsSphere) return;

		if (node.IsTerminal())
		{
			CompactLedge ledge = node.CompactLedge;
			this.CheckRayAgainstCompactLedgeObjectSpace(ledge);
			return;
		}

		CheckRayAgainstLedgeTreeNodeObjectSpace(node.LeftSon);
		CheckRayAgainstLedgeTreeNodeObjectSpace(node.RightSon);
	}

	public void CheckRayAgainstCompactSurfaceObjectSpace(CompactSurface compactSurfaceToCompare)
	{
		CompactLedgeTreeNode rootNode;
		rootNode = compactSurfaceToCompare.LedgeTreeRoot;
		CheckRayAgainstLedgeTreeNodeObjectSpace(rootNode);
	}

	public ObjectSpaceRaySolver(RaySolver raySolver, RealObject realObject) => Reset(raySolver, realObject);

	[MemberNotNull(nameof(TargetObject), nameof(HitListener))]
	public void Reset(RaySolver raySolver, RealObject realObject)
	{
		TargetObject = realObject;
		HitListener = raySolver;

		ObjectCache objectCache = TargetObject.GetCacheObjectNoLock();

		objectCache.TransformPositionToObjectCoords(in raySolver.RayStartPoint, ref this.RayStartPoint);
		objectCache.TransformVectorToObjectCoords(in raySolver.RayDirection, ref this.RayDirection);
		this.RayLength = raySolver.RayLength;
		this.RayEndPoint.AddMultiple(in this.RayStartPoint, in this.RayDirection, this.RayLength);
		this.RayCenterPoint.Set(in this.RayStartPoint);
		this.RayCenterPoint.AddMultiple(in this.RayDirection, this.RayLength * 0.5f);
	}
}
