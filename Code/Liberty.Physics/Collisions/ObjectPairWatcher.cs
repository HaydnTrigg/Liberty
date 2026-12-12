using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class ObjectPairWatcher : Collision, ICollisionDelegator
{
	private readonly ObjectPairSynapse[] _synapses = { new ObjectPairSynapse(), new ObjectPairSynapse() };
	private readonly IndexedVectorList<Collision> _minDistances = new IndexedVectorList<Collision>();

	protected ObjectPairSynapse GetSynapse(int synapseIndex) { return _synapses[synapseIndex]; }

	public void HullLimitExceededEvent()
	{
		RealObject firstObject = GetSynapse(0)._realObject;
		RealObject secondObject = GetSynapse(1)._realObject;

		float firstRange = 0, secondRange = 0;
		PhysicsEnvironment environment = firstObject.GetEnvironment();
		environment.GetRangeManager().GetCollisionRangeBetweenObjects(firstObject, secondObject, ref firstRange, ref secondRange);

		MinDistanceManager.CreateExactMinDistances(firstObject, secondObject, firstRange + secondRange, _minDistances, null, null, null, null, this);
		PhysicsTime currentTime = environment.GetCurrentTime();
		firstObject.GetHullManager().UpdateSynapse(GetSynapse(0), currentTime, firstRange);
		secondObject.GetHullManager().UpdateSynapse(GetSynapse(1), currentTime, secondRange);
	}

	public void HullManagerIsGoingToBeDeletedEvent()
	{
		Delete();
	}

	public ObjectPairWatcher(ICollisionDelegator delegator, RealObject firstObject, RealObject secondObject) : base(delegator)
	{
		_minDistances = new IndexedVectorList<Collision>(8);
		GetSynapse(0).InitializeObjectPairSynapse(this, firstObject);
		GetSynapse(1).InitializeObjectPairSynapse(this, secondObject);
		HullLimitExceededEvent();
	}

	protected override void Destruct()
	{
		for (int collisionIndex = _minDistances.Count() - 1; collisionIndex >= 0; collisionIndex--)
		{
			Collision collision = _minDistances.ElementAt(collisionIndex);
			collision.Delete();
		}
		Delegator.CollisionIsGoingToBeDeletedEvent(this);
		_synapses[1].Delete();
		_synapses[0].Delete();
		base.Destruct();
	}

	public void CollisionIsGoingToBeDeletedEvent(Collision collision)
	{
		_minDistances.RemoveAndAllowResort(collision);
	}

	public override void GetObjects(Span<RealObject> objectsOut)
	{
		objectsOut[0] = GetSynapse(0)._realObject;
		objectsOut[1] = GetSynapse(1)._realObject;
	}

	public override void GetLedges(Span<CompactLedge> ledgesOut)
	{
		ledgesOut[0] = null;
		ledgesOut[1] = null;
	}
}
