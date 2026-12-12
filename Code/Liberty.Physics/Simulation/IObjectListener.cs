namespace Liberty.Physics.Simulation;

internal interface IObjectListener
{
	void EventObjectDeleted(ObjectEvent objectEvent);
	void EventObjectRevived(ObjectEvent objectEvent);
	void EventObjectFrozen(ObjectEvent objectEvent);
}
