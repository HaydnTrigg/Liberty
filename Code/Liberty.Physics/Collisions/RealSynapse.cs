using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class RealSynapse : Synapse
{
	public void UpdateSynapse(CompactEdge edge, SynapsePolygonStatus status)
	{
		Edge = edge;
		Status = (short)status;
	}

	internal RealSynapse() { }

	protected internal void InitializeSynapse(MinDistance minDistance, RealObject objectToLink, CompactEdge edge, SynapsePolygonStatus status)
	{
		base.InitializeSynapseReal((MinDistanceBase)minDistance, objectToLink);
		UpdateSynapse(edge, status);
	}

	public Core GetCore() { return LinkedObject.PhysicalCore; }

	public HullManager GetHullManager() { return GetObject().GetHullManager(); }

	public RealSynapse GetNext() { return (RealSynapse)Next; }

	public MinDistance GetMinDistance() { return (MinDistance)GetOwnerMinDistance(); }

	protected internal void RemoveExactSynapseFromObject()
	{
		if (Next != null) Next.Previous = Previous;
		if (Previous != null)
		{
			Previous.Next = Next;
		}
		else
		{
			LinkedObject._exactSynapses = GetNext();
		}
	}

	protected internal void InsertExactSynapseInObject()
	{
		this.Next = LinkedObject._exactSynapses;
		if (this.Next != null)
		{
			this.Next.Previous = this;
		}
		this.Previous = null;
		LinkedObject._exactSynapses = this;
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
			LinkedObject._invalidSynapses = GetNext();
		}
	}

	protected internal void InsertInvalidSynapseInObject()
	{
		this.Next = LinkedObject._invalidSynapses;
		if (this.Next != null)
		{
			this.Next.Previous = this;
		}
		this.Previous = null;
		LinkedObject._invalidSynapses = this;
	}

	public float InsertInHullManager(float relativeHullTime)
	{
		PhysicsTime time = LinkedObject.GetEnvironment().GetCurrentTime();
		return LinkedObject.ToReal().GetHullManager().InsertSynapse(this, time, relativeHullTime);
	}

	public float InsertLazyInHullManager(float relativeHullTime)
	{
		return LinkedObject.ToReal().GetHullManager().InsertLazySynapse(this, relativeHullTime);
	}
}
