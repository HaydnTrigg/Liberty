using Liberty.Physics.Simulation;

namespace Liberty.Physics.Collisions;

internal class CollisionGroupFilter : ICollisionFilter
{
	public bool CheckObjectsForCollisionDetection(RealObject firstObject, RealObject secondObject)
	{
		string firstGroupId = firstObject.NoCollisionGroupIdentifier;
		string secondGroupId = secondObject.NoCollisionGroupIdentifier;
		if (firstGroupId.Length == 0 || secondGroupId.Length == 0)
		{
			return true;
		}

		if (firstGroupId == secondGroupId)
		{
			return (false);
		}

		return (true);
	}

	public CollisionGroupFilter()
	{
	}

	public virtual void EnvironmentWillBeDeleted()
	{
		return;
	}
}
