using System;
using Liberty.Physics.Simulation;

namespace Liberty.Physics.Collisions;

internal class Synapse : HullListener
{
	public Synapse? Next, Previous;

	public RealObject LinkedObject => _linkedObject ?? throw new InvalidOperationException("The synapse is not linked.");
	private RealObject? _linkedObject;

	public CompactEdge Edge
	{
		get => _edge ?? throw new InvalidOperationException("The synapse has no edge.");
		set => _edge = value;
	}
	private CompactEdge? _edge;

	protected internal MinDistanceBase OwnerMinDistance { get; }

	protected internal SynapsePolygonStatus Status;

	protected Synapse(MinDistanceBase ownerMinDistance) { OwnerMinDistance = ownerMinDistance; }

	public override HullElementType GetHullElementType() { return HullElementType.Polygon; }

	public RealObject GetObject() { return LinkedObject; }

	public SynapsePolygonStatus GetStatus() { return Status; }

	public CompactEdge GetEdge() { return Edge; }

	public MinDistanceBase GetOwnerMinDistance() { return OwnerMinDistance; }

	public void InitializeSynapseReal(RealObject objectToLink)
	{
		_linkedObject = objectToLink;
	}

	public CompactLedge GetLedge()
	{
		return Edge.GetCompactLedge();
	}

	public override void HullManagerIsReset(float hullTimeShift, float centerHullTimeShift)
	{
		MinDistance minDistance = (MinDistance)this.GetOwnerMinDistance();
		minDistance.HullManagerIsReset(hullTimeShift, centerHullTimeShift);
	}

	public override void HullLimitExceededEvent(float hullIntrusionValue)
	{
		MinDistance minDistance = (MinDistance)this.GetOwnerMinDistance();
		minDistance.MinDistanceHullLimitExceededEvent(hullIntrusionValue);
	}

	public override void HullManagerIsGoingToBeDeletedEvent()
	{
		this.GetOwnerMinDistance().Delete();
	}
}
