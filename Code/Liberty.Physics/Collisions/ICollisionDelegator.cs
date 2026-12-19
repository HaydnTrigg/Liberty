namespace Liberty.Physics.Collisions;

internal interface ICollisionDelegator
{
	void CollisionIsGoingToBeDeletedEvent(Collision collision);

	void ChangeSpawnedMinDistanceCount(int change) {; }

	int GetSpawnedMinDistanceCount() => -1;
}
