using Liberty.Physics.Collisions;
using Liberty.Physics.Simulation;
using Liberty.Physics.SurfaceManagers;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.World;

public sealed class PhysicsShape
{
	internal readonly PolygonSurfaceManager _surfaceManager;
	private readonly IPhysicsObjectUser _user;

	public PhysicsShape(PhysicsSurface surface, IPhysicsObjectUser user)
	{
		_surfaceManager = new MaskedSurfaceManager(surface.CompactSurface, this);
		_user = user;
	}

	private bool PartPresent(uint part) => _user.HasPart(part);

	private void RemoveMissingParts(List<CompactLedge> ledges)
	{
		for (int ledgeIndex = ledges.Count - 1; ledgeIndex >= 0; ledgeIndex--)
		{
			if (!PartPresent((uint)ledges[ledgeIndex].ClientData))
			{
				ledges.RemoveAt(ledgeIndex);
			}
		}
	}

	private sealed class MaskedSurfaceManager : PolygonSurfaceManager
	{
		private readonly PhysicsShape _shape;

		public MaskedSurfaceManager(CompactSurface compactSurface, PhysicsShape shape) : base(compactSurface) => _shape = shape;

		public override void GetAllLedgesWithinRadius(in FloatPoint observerPositionObjectSpace, float radius, CompactLedge? rootLedge,
			CompactLedge? otherReferenceLedge, List<CompactLedge> resultingLedges)
		{
			base.GetAllLedgesWithinRadius(in observerPositionObjectSpace, radius, rootLedge, otherReferenceLedge, resultingLedges);
			_shape.RemoveMissingParts(resultingLedges);
		}

		protected override ObjectSpaceRaySolver CreateRaySolver(RaySolver raySolver, RealObject realObject) =>
			new RaySolverMaskedSurface(raySolver, realObject, _shape);
	}

	private sealed class RaySolverMaskedSurface : ObjectSpaceRaySolver
	{
		private readonly PhysicsShape _shape;

		public RaySolverMaskedSurface(RaySolver raySolver, RealObject realObject, PhysicsShape shape) : base(raySolver, realObject) => _shape = shape;

		public override bool CheckRayAgainstCompactLedgeObjectSpace(CompactLedge ledgeToCompare)
		{
			if (_shape.PartPresent((uint)ledgeToCompare.ClientData))
			{
				return base.CheckRayAgainstCompactLedgeObjectSpace(ledgeToCompare);
			}
			return false;
		}
	}
}
