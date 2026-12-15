namespace Liberty.Physics.World;

public interface IPhysicsWorldUser
{
	bool CanCollide(IPhysicsObjectUser? first, IPhysicsObjectUser? second);

	void ObjectChanged(IPhysicsObjectUser? user, PhysicsObjectEvent objectEvent);

	void Collided(in PhysicsCollision collision);
}
