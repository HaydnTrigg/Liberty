namespace Liberty.Physics.Collisions;

internal interface ICollisionDelegator
{
	void CollisionIsGoingToBeDeletedEvent(Collision collision);

	void ChangeSpawnedMinDistanceCount(int change) {; }

	int GetSpawnedMinDistanceCount() { return -1; }
}
