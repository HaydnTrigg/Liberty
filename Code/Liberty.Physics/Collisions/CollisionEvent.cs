using Liberty.Physics.Simulation;

namespace Liberty.Physics.Collisions;

internal class CollisionEvent
{
	public float TimeSinceLastCollision;

	public required ContactSituation ContactSituation;
}
