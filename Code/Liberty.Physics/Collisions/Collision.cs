using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal abstract class Collision : TimeEvent, IIndexedVectorListElement
{
	public ICollisionDelegator Delegator;

	public FixedArray2<int> IndexedVectorIndices;

	public int GetIndexInList(int side) { return IndexedVectorIndices[side]; }

	public void SetIndexInList(int oldIndex, int newIndex)
	{
		if (IndexedVectorIndices[0] == oldIndex)
		{
			IndexedVectorIndices[0] = newIndex;
		}
		else
		{
			IndexedVectorIndices[1] = newIndex;
		}
	}

	public abstract void GetObjects(Span<RealObject> objectsOut);

	public abstract void GetLedges(Span<CompactLedge?> ledgesOut);

	public virtual void DelegatorIsGoingToBeDeletedEvent()
	{
		Delete();
	}

	public void Delete() => Destruct();

	public Collision(ICollisionDelegator delegator) { Delegator = delegator; IndexedVectorIndices[0] = IndexedVectorIndices[1] = -1; }

	protected virtual void Destruct()
	{
		if (this == MinDistance.s_currentImpactMinDistance)
		{
			MinDistance.s_currentImpactMinDistance = null;
		}
		if (this == MinDistance.s_deleteAfterImpact)
		{
			MinDistance.s_deleteAfterImpact = null;
		}
	}
}
