using Liberty.Physics.Collisions;

namespace Liberty.Physics.Simulation;

internal interface IPhantomListener
{
	void MinDistanceEnteredVolume(PhantomController controller, MinDistanceBase minDistance);
	void MinDistanceLeftVolume(PhantomController controller, MinDistanceBase minDistance);
	void PhantomIsGoingToBeDeletedEvent();
}
