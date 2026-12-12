using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class FrictionSynapse
{
	public FrictionSynapse Next, Previous;
	public RealObject OwnerObject;

	protected ContactPoint ControllingContactPoint;
	protected SynapsePolygonStatus Status;

	public CompactEdge Edge;

	public RealObject GetObject() { return OwnerObject; }
	public FrictionSynapse GetNext() { return Next; }
	public ContactPoint GetContactPoint() { return ControllingContactPoint; }
	public void SetContactPoint(ContactPoint contactPoint) { ControllingContactPoint = contactPoint; }

	public SynapsePolygonStatus GetStatus() { return Status; }

	public void RemoveFromObject()
	{
		if (Next != null) Next.Previous = Previous;
		if (Previous != null)
		{
			Previous.Next = Next;
		}
		else
		{
			OwnerObject._frictionSynapses = GetNext();
		}
	}

	public void InitializeFrictionSynapse(ContactPoint contactPoint,
		RealObject realObject,
		CompactEdge edge,
		SynapsePolygonStatus status)
	{
		OwnerObject = realObject;
		SetContactPoint(contactPoint);
		Next = realObject._frictionSynapses;
		Previous = null;
		if (Next != null) Next.Previous = this;
		realObject._frictionSynapses = this;

		Status = status;
		Edge = edge;
	}

	public int GetMaterialIndex()
	{
		return this.Edge.GetTriangle().GetMaterialIndex();
	}

	public bool IsSameAs(RealSynapse otherSynapse)
	{
		FrictionSynapse thisSynapse = this;

		SynapsePolygonStatus synapseStatus = thisSynapse.GetStatus();
		if (synapseStatus != otherSynapse.GetStatus()) return false;

		switch (synapseStatus)
		{
			case SynapsePolygonStatus.Point:
			{
				CompactLedge thisLedge = thisSynapse.Edge.GetCompactLedge();
				CompactLedge otherLedge = otherSynapse.Edge.GetCompactLedge();
				if (thisLedge != otherLedge) return false;

				if (thisSynapse.Edge.GetStartPointIndex() != otherSynapse.Edge.GetStartPointIndex())
				{
					return false;
				}
				return true;
			}
			case SynapsePolygonStatus.Triangle:
			{
				if (thisSynapse.Edge.GetTriangle() == otherSynapse.Edge.GetTriangle())
				{
					return true;
				}
				else
				{
					return false;
				}
			}
			case SynapsePolygonStatus.Ball:
				return true;
			case SynapsePolygonStatus.Edge:
			{
				if (thisSynapse.Edge == otherSynapse.Edge || thisSynapse.Edge.GetOpposite() == otherSynapse.Edge)
				{
					return true;
				}
				else
				{
					return false;
				}
			}
			default:
				throw PhysicsLog.FatalError();
		}
	}
}
