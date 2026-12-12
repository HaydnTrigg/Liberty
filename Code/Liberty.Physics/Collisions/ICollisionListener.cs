namespace Liberty.Physics.Collisions;

internal interface ICollisionListener
{
	void EventPostCollision(CollisionEvent collisionEvent);
}
