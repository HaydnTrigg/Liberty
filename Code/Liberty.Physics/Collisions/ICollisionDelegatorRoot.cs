using Liberty.Physics.Simulation;

namespace Liberty.Physics.Collisions;

internal interface ICollisionDelegatorRoot : ICollisionDelegator
{
	void ObjectIsRemovedFromCollisionDetection(RealObject realObject);

	Collision DelegateCollisionsForObject(RealObject baseObject, RealObject collidingObject);

	void EnvironmentIsGoingToBeDeletedEvent();
}
