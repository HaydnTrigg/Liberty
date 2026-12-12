using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class PsiTimeEvent : TimeEvent
{
	public PsiTimeEvent() { }

	public override void SimulateTimeEvent(PhysicsEnvironment environment)
	{
		TimeManager timeManager = environment.GetTimeManager();
		float deltaPsiTime = environment.GetDeltaPsiTime();
		environment._timeOfLastPsi = environment.GetCurrentTime();
		environment._timeOfNextPsi = environment._timeOfLastPsi + deltaPsiTime;
		float eventTime = environment._timeOfLastPsi.GetTime();
		{
			MinListEnumerator enumerator = new MinListEnumerator(timeManager.EventsByTime);
			while (enumerator.HasNextElement())
			{
				ref MinListElement listElement = ref enumerator.GetNextElementHeader();
				listElement.Value -= eventTime;
			}
			timeManager.EventsByTime.MinValue -= eventTime;
		}
		timeManager.BaseTime = environment._timeOfLastPsi;
		environment.SimulatePsi();
		environment._timeManager.InsertEvent(this, environment._timeOfNextPsi);
	}
}
