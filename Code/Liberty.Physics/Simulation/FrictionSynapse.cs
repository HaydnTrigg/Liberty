using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;
using System.Diagnostics;

namespace Liberty.Physics.Simulation;

internal class FrictionSynapse
{
	public FrictionSynapse? Next, Previous;
	public RealObject OwnerObject;

	public readonly ContactPoint ContactPoint;
	public readonly SynapsePolygonStatus Status;

	public CompactEdge Edge;

	public void RemoveFromObject()
	{
		if (Next != null) Next.Previous = Previous;
		if (Previous != null)
		{
			Previous.Next = Next;
		}
		else
		{
			OwnerObject.FrictionSynapses = Next;
		}
	}

	public FrictionSynapse(ContactPoint contactPoint,
		RealObject realObject,
		CompactEdge edge,
		SynapsePolygonStatus status)
	{
		OwnerObject = realObject;
		ContactPoint = contactPoint;
		Next = realObject.FrictionSynapses;
		Previous = null;
		if (Next != null) Next.Previous = this;
		realObject.FrictionSynapses = this;

		Status = status;
		Edge = edge;
	}

	public int MaterialIndex => Edge.Triangle.MaterialIndex;

	public bool IsSameAs(RealSynapse otherSynapse)
	{
		FrictionSynapse thisSynapse = this;

		SynapsePolygonStatus synapseStatus = thisSynapse.Status;
		if (synapseStatus != otherSynapse.Status) return false;

		switch (synapseStatus)
		{
			case SynapsePolygonStatus.Point:
			{
				CompactLedge thisLedge = thisSynapse.Edge.CompactLedge;
				CompactLedge otherLedge = otherSynapse.Edge.CompactLedge;
				if (thisLedge != otherLedge) return false;

				if (thisSynapse.Edge.StartPointIndex != otherSynapse.Edge.StartPointIndex)
				{
					return false;
				}
				return true;
			}
			case SynapsePolygonStatus.Triangle:
			{
				if (thisSynapse.Edge.Triangle == otherSynapse.Edge.Triangle)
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
				if (thisSynapse.Edge == otherSynapse.Edge || thisSynapse.Edge.Opposite == otherSynapse.Edge)
				{
					return true;
				}
				else
				{
					return false;
				}
			}
			default:
				throw new UnreachableException();
		}
	}
}
