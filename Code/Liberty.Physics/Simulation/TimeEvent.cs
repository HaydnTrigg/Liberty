using Liberty.Physics.Utility;
using System.Diagnostics;

namespace Liberty.Physics.Simulation;

internal class TimeEvent
{
	public int MinListIndex;

	public TimeEvent() { }

	public virtual void SimulateTimeEvent(PhysicsEnvironment environment) => throw new UnreachableException();
}
