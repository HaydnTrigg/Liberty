using Liberty.Physics.Collisions;

namespace Liberty.Physics.Simulation;

internal class ApplicationEnvironment
{
	public int CacheObjectCount;

	public ICollisionFilter? CollisionFilter;

	public ApplicationEnvironment()
	{
		CacheObjectCount = 256;
	}
}
