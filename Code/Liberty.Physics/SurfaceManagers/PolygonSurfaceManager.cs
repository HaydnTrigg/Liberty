using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.SurfaceManagers;

internal class PolygonSurfaceManager : SurfaceManager
{
	protected CompactSurface Surface;

	public CompactSurface GetCompactSurface() { return this.Surface; }
	public PolygonSurfaceManager(CompactSurface compactSurface) { this.Surface = compactSurface; }

	public override void InsertAllLedgesHittingRay(RaySolver raySolver, RealObject realObject)
	{
		ObjectSpaceRaySolver objectSpaceRaySolver = new ObjectSpaceRaySolver(raySolver, realObject);
		CompactSurface surface = this.GetCompactSurface();
		objectSpaceRaySolver.CheckRayAgainstCompactSurfaceObjectSpace(surface);
	}

	public override void GetAllLedgesWithinRadius(in FloatPoint visitorPositionObjectSpace, float radius,
		CompactLedge? rootLedge, CompactLedge? otherReferenceLedge,
		BigVectorList<CompactLedge> resultingLedges)
	{
		PolygonSurfaceManagerSolver solver = default;
		if (rootLedge == null)
		{
			CompactLedgeTreeNode rootNode = Surface.GetCompactLedgeTreeRoot();
			solver.TraverseCluster(rootNode, in visitorPositionObjectSpace, radius, resultingLedges);
		}
		else
		{
			CompactLedgeTreeNode rootNode = rootLedge.GetLedgeTreeNode();
			solver.TraverseCluster(rootNode.LeftSon(), in visitorPositionObjectSpace, radius, resultingLedges);
			solver.TraverseCluster(rootNode.RightSon(), in visitorPositionObjectSpace, radius, resultingLedges);
		}
		return;
	}

	public override void GetMassCenter(ref FloatPoint massCenterOut)
	{
		massCenterOut.Set(Surface.MassCenter.Coordinates);
	}

	public override void GetRotationInertia(ref FloatPoint rotationInertiaOut)
	{
		rotationInertiaOut.Set(Surface.RotationInertia.Coordinates);
	}

	public override void GetRadiusAndRadiusDeviationToGivenCenter(in FloatPoint center, ref float radius, ref float radiusDeviation)
	{
		FloatPoint massCenter = default;
		massCenter.Set(Surface.MassCenter.Coordinates);

		float centerShift = massCenter.SquaredDistanceTo(in center);
		centerShift = MathF.Sqrt(centerShift);
		radius = Surface.UpperLimitRadius + centerShift;
		radiusDeviation = Surface.MaxFactorSurfaceDeviation * CompactSurface.DeviationStepSize *
			Surface.UpperLimitRadius + centerShift;
	}

	public override CompactLedge? GetSingleConvex()
	{
		CompactLedgeTreeNode root = Surface.GetCompactLedgeTreeRoot();
		if (root.IsTerminal()) return root.GetCompactLedge();
		return root.GetCompactHull();
	}

	public override void AddReferenceToLedge()
	{
		return;
	}

	public override void RemoveReferenceToLedge()
	{
		return;
	}
}
