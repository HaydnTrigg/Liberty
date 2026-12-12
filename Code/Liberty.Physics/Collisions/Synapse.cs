using Liberty.Physics.Simulation;

namespace Liberty.Physics.Collisions;

internal class Synapse : HullListener
{
	public Synapse Next, Previous;

	public RealObject LinkedObject;

	public CompactEdge Edge;

	protected internal MinDistanceBase OwnerMinDistance;

	protected internal short Status;

	public override HullElementType GetHullElementType() { return HullElementType.Polygon; }

	public RealObject GetObject() { return LinkedObject; }

	public SynapsePolygonStatus GetStatus() { return (SynapsePolygonStatus)Status; }

	public CompactEdge GetEdge() { return Edge; }

	public MinDistanceBase GetOwnerMinDistance() { return OwnerMinDistance; }

	public void SetOwnerMinDistance(MinDistanceBase minDistance) { OwnerMinDistance = minDistance; }

	public void InitializeSynapseReal(MinDistanceBase minDistance, RealObject objectToLink)
	{
		SetOwnerMinDistance(minDistance);
		LinkedObject = objectToLink;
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
