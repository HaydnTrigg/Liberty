using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.SurfaceManagers;

internal class PolygonSurfaceManager : SurfaceManager
{
	public readonly CompactSurface Surface;

	private ObjectSpaceRaySolver? _raySolver;

	public PolygonSurfaceManager(CompactSurface compactSurface) => this.Surface = compactSurface;

	protected virtual ObjectSpaceRaySolver CreateRaySolver(RaySolver raySolver, RealObject realObject) => new(raySolver, realObject);

	public override void InsertAllLedgesHittingRay(RaySolver raySolver, RealObject realObject)
	{
		if (_raySolver == null)
		{
			_raySolver = CreateRaySolver(raySolver, realObject);
		}
		else
		{
			_raySolver.Reset(raySolver, realObject);
		}
		_raySolver.CheckRayAgainstCompactSurfaceObjectSpace(this.Surface);
	}

	public override void GetAllLedgesWithinRadius(in FloatPoint visitorPositionObjectSpace, float radius,
		CompactLedge? rootLedge, CompactLedge? otherReferenceLedge,
		List<CompactLedge> resultingLedges)
	{
		PolygonSurfaceManagerSolver solver = default;
		if (rootLedge == null)
		{
			CompactLedgeTreeNode rootNode = Surface.LedgeTreeRoot;
			solver.TraverseCluster(rootNode, in visitorPositionObjectSpace, radius, resultingLedges);
		}
		else
		{
			CompactLedgeTreeNode rootNode = rootLedge.LedgeTreeNode;
			solver.TraverseCluster(rootNode.LeftSon, in visitorPositionObjectSpace, radius, resultingLedges);
			solver.TraverseCluster(rootNode.RightSon, in visitorPositionObjectSpace, radius, resultingLedges);
		}
		return;
	}

	public override void GetMassCenter(ref FloatPoint massCenterOut) => massCenterOut.Set(Surface.MassCenter.Coordinates);

	public override void GetRotationInertia(ref FloatPoint rotationInertiaOut) => rotationInertiaOut.Set(Surface.RotationInertia.Coordinates);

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
		CompactLedgeTreeNode root = Surface.LedgeTreeRoot;
		if (root.IsTerminal()) return root.CompactLedge;
		return root.CompactHull;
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
