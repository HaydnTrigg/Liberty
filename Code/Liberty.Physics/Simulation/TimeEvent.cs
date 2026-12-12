using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class TimeEvent
{
	public int MinListIndex;

	public TimeEvent() { }

	public virtual void SimulateTimeEvent(PhysicsEnvironment environment) { throw PhysicsLog.FatalError(); }
}
