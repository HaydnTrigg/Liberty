using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class RealSynapse : Synapse
{
	public void UpdateSynapse(CompactEdge edge, SynapsePolygonStatus status)
	{
		Edge = edge;
		Status = status;
	}

	internal RealSynapse(MinDistanceBase ownerMinDistance) : base(ownerMinDistance) { }

	protected internal void InitializeSynapse(RealObject objectToLink, CompactEdge edge, SynapsePolygonStatus status)
	{
		base.InitializeSynapseReal(objectToLink);
		UpdateSynapse(edge, status);
	}

	public RealSynapse? GetNext() => (RealSynapse?)Next;

	public MinDistance GetMinDistance() => (MinDistance)OwnerMinDistance;

	protected internal void RemoveExactSynapseFromObject()
	{
		if (Next != null) Next.Previous = Previous;
		if (Previous != null)
		{
			Previous.Next = Next;
		}
		else
		{
			LinkedObject.ExactSynapses = GetNext();
		}
	}

	protected internal void InsertExactSynapseInObject()
	{
		this.Next = LinkedObject.ExactSynapses;
		if (this.Next != null)
		{
			this.Next.Previous = this;
		}
		this.Previous = null;
		LinkedObject.ExactSynapses = this;
	}

	protected internal void RemoveInvalidSynapseFromObject()
	{
		if (Next != null) Next.Previous = Previous;
		if (Previous != null)
		{
			Previous.Next = Next;
		}
		else
		{
			LinkedObject.InvalidSynapses = GetNext();
		}
	}

	protected internal void InsertInvalidSynapseInObject()
	{
		this.Next = LinkedObject.InvalidSynapses;
		if (this.Next != null)
		{
			this.Next.Previous = this;
		}
		this.Previous = null;
		LinkedObject.InvalidSynapses = this;
	}

	public float InsertInHullManager(float relativeHullTime)
	{
		PhysicsTime time = LinkedObject.Environment.CurrentTime;
		return LinkedObject.ToReal().HullManager.InsertSynapse(this, time, relativeHullTime);
	}

	public float InsertLazyInHullManager(float relativeHullTime) => LinkedObject.ToReal().HullManager.InsertLazySynapse(this, relativeHullTime);
}
