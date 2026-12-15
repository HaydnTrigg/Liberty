using Liberty.Physics.Collisions;
using Liberty.Physics.Simulation;
using Liberty.Physics.SurfaceManagers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.World;

public sealed class PhysicsShape
{
	internal readonly PolygonSurfaceManager _surfaceManager;
	private readonly PhysicsSurface _surface;
	private readonly IPhysicsObjectUser _user;

	public PhysicsShape(PhysicsSurface surface, IPhysicsObjectUser user)
	{
		_surfaceManager = new MaskedSurfaceManager(surface.CompactSurface, this);
		_surface = surface;
		_user = user;
		surface.AddReference();
	}

	public void Destroy()
	{
		_surface.Release();
	}

	private bool PartPresent(uint part)
	{
		return _user.HasPart(part);
	}

	private void RemoveMissingParts(BigVectorList<CompactLedge> ledges)
	{
		for (int ledgeIndex = ledges.Count() - 1; ledgeIndex >= 0; ledgeIndex--)
		{
			if (!PartPresent((uint)ledges.ElementAt(ledgeIndex).GetClientData()))
			{
				ledges.RemoveAt(ledgeIndex);
			}
		}
	}

	private sealed class MaskedSurfaceManager : PolygonSurfaceManager
	{
		private readonly PhysicsShape _shape;

		public MaskedSurfaceManager(CompactSurface compactSurface, PhysicsShape shape) : base(compactSurface)
		{
			_shape = shape;
		}

		public override void GetAllLedgesWithinRadius(in FloatPoint observerPositionObjectSpace, float radius, CompactLedge? rootLedge,
			CompactLedge? otherReferenceLedge, BigVectorList<CompactLedge> resultingLedges)
		{
			base.GetAllLedgesWithinRadius(in observerPositionObjectSpace, radius, rootLedge, otherReferenceLedge, resultingLedges);
			_shape.RemoveMissingParts(resultingLedges);
		}

		public override void InsertAllLedgesHittingRay(RaySolver raySolver, RealObject realObject)
		{
			RaySolverMaskedSurface maskedRaySolver = new(raySolver, realObject, _shape);
			maskedRaySolver.CheckRayAgainstCompactSurfaceObjectSpace(Surface);
		}
	}

	private sealed class RaySolverMaskedSurface : ObjectSpaceRaySolver
	{
		private readonly PhysicsShape _shape;

		public RaySolverMaskedSurface(RaySolver raySolver, RealObject realObject, PhysicsShape shape) : base(raySolver, realObject)
		{
			_shape = shape;
		}

		public override bool CheckRayAgainstCompactLedgeObjectSpace(CompactLedge ledgeToCompare)
		{
			if (_shape.PartPresent((uint)ledgeToCompare.GetClientData()))
			{
				return base.CheckRayAgainstCompactLedgeObjectSpace(ledgeToCompare);
			}
			return false;
		}
	}
}
