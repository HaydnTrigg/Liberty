using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.SurfaceManagers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal static class RotationInertiaSolver
{
	public static ResultCode CalculateMassCenterAndRotationInertiaOfLedges(
		BigVectorList<CompactLedge> allLedges,
		ref FloatPoint massCenterOut,
		ref FloatPoint rotationInertiaOut)
	{
		TransformMatrix transform = default;
		transform.SetIdentity();

		CompactLedgeMassCenterFinder massCenterFinder = new CompactLedgeMassCenterFinder();
		massCenterFinder.IntegrateLedges(allLedges);

		float surfaceScale = MathF.Sqrt(massCenterFinder.SquaredNormalLengthSum);
		if (massCenterFinder.DeterminantSum > surfaceScale * surfaceScale * surfaceScale * 1e-9f)
		{
			transform.SetIdentity();
			transform.Translation = massCenterFinder.GetMassCenter();
			massCenterOut.Set(in transform.GetPosition());

			FloatPoint planarInertia = default;
			FloatPoint checkCenter = default;
			FindCenterAndInertiaAlongAxis(allLedges, 0, 1, 2, in transform, ref checkCenter.Coordinates[0], ref planarInertia.Coordinates[0]);
			FindCenterAndInertiaAlongAxis(allLedges, 1, 2, 0, in transform, ref checkCenter.Coordinates[1], ref planarInertia.Coordinates[1]);
			FindCenterAndInertiaAlongAxis(allLedges, 2, 0, 1, in transform, ref checkCenter.Coordinates[2], ref planarInertia.Coordinates[2]);

			{
				float inertiaX = planarInertia.Coordinates[0];
				float inertiaY = planarInertia.Coordinates[1];
				float inertiaZ = planarInertia.Coordinates[2];
				inertiaX *= inertiaX; inertiaY *= inertiaY; inertiaZ *= inertiaZ;
				float rotationInertiaX = MathF.Sqrt(inertiaY + inertiaZ);
				float rotationInertiaY = MathF.Sqrt(inertiaX + inertiaZ);
				float rotationInertiaZ = MathF.Sqrt(inertiaX + inertiaY);
				rotationInertiaOut.Set(rotationInertiaX, rotationInertiaY, rotationInertiaZ);
			}
			return ResultCode.Success;
		}
		else
		{
			float radius;
			FloatPoint minExtents = default, maxExtents = default;

			CompactLedgeSolver.CalculateBoundingBox(allLedges.ElementAt(0), ref minExtents, ref maxExtents);
			for (int ledgeIndex = allLedges.Count() - 1; ledgeIndex > 0; ledgeIndex--)
			{
				FloatPoint ledgeMin = default, ledgeMax = default;
				CompactLedge ledge = allLedges.ElementAt(ledgeIndex);
				CompactLedgeSolver.CalculateBoundingBox(ledge, ref ledgeMin, ref ledgeMax);
				minExtents.ComponentwiseMin(in ledgeMin);
				maxExtents.ComponentwiseMax(in ledgeMax);
			}
			massCenterOut.SetInterpolate(in minExtents, in maxExtents, 0.5f);
			radius = 0.5f * MathF.Sqrt(minExtents.SquaredDistanceTo(in maxExtents));
			float estimatedInertia = radius * radius * 0.5f;
			rotationInertiaOut.Set(estimatedInertia, estimatedInertia, estimatedInertia);
			return ResultCode.Fault;
		}
	}

	public static void FindCenterAndInertiaAlongAxis(BigVectorList<CompactLedge> ledges,
		int xAxis, int yAxis, int zAxis, in TransformMatrix transform,
		ref float center, ref float inertia)
	{
		CompactLedgeMassCenterSolver solver = new CompactLedgeMassCenterSolver(in transform);
		for (int ledgeIndex = ledges.Count() - 1; ledgeIndex >= 0; ledgeIndex--)
		{
			CompactLedge ledge = ledges.ElementAt(ledgeIndex);
			CompactTriangle triangle;
			int triangleIndex;
			for (triangleIndex = 0, triangle = ledge.GetFirstTriangle();
				triangleIndex < ledge.GetTriangleCount();
				triangleIndex++, triangle = triangle.GetNextTriangle())
			{
				solver.IntegrateTriangle(ledge, triangle, xAxis, yAxis, zAxis);
			}
		}
		if (solver.Volume < NumericLimits.DoubleEpsilon)
		{
			center = 0.0f;
			inertia = 1.0f;
		}
		else
		{
			center = solver.FirstMoment / solver.Volume;
			inertia = solver.SecondMoment / solver.Volume;
		}
	}

	public static ResultCode CalculateMassCenterAndRotationInertia(
		CompactSurface compactSurface,
		ref FloatPoint massCenterOut,
		ref FloatPoint rotationInertiaOut)
	{
		BigVectorList<CompactLedge> allLedges = new BigVectorList<CompactLedge>(128);
		CompactLedgeSolver.GetAllLedges(compactSurface, allLedges);

		return CalculateMassCenterAndRotationInertiaOfLedges(allLedges, ref massCenterOut, ref rotationInertiaOut);
	}
}
