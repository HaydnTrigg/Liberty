using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal abstract class EventManager
{
	public virtual void SimulateVariableTimeStep(TimeManager timeManager, PhysicsEnvironment environment, PsiTimeEvent psiEvent, float deltaPsiTime)
	{
		int psiCounter = 0;
		while (true)
		{
			float eventTime = timeManager.EventsByTime.FindMinValue();
			TimeEvent @event = (TimeEvent)timeManager.EventsByTime.FindMinElement();

			timeManager.SetEnvironmentTime(environment, timeManager.BaseTime + eventTime);

			if (@event == psiEvent)
			{
				psiCounter++;
				if (psiCounter == 2)
				{
					break;
				}
				environment.SetDeltaPsiTime(deltaPsiTime);
			}
			timeManager.EventsByTime.RemoveElement((uint)@event.MinListIndex);
			@event.MinListIndex = MinList.Unused;

			@event.SimulateTimeEvent(environment);
		}
	}
}
