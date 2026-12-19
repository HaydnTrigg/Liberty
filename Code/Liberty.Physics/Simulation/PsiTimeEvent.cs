using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class PsiTimeEvent : TimeEvent
{
	public PsiTimeEvent() { }

	public override void SimulateTimeEvent(PhysicsEnvironment environment)
	{
		TimeManager timeManager = environment.TimeManager;
		float deltaPsiTime = environment.DeltaPsiTime;
		environment.TimeOfLastPsi = environment.CurrentTime;
		environment.TimeOfNextPsi = environment.TimeOfLastPsi + deltaPsiTime;
		float eventTime = environment.TimeOfLastPsi.Time;
		MinListEnumerator enumerator = new MinListEnumerator(timeManager.EventsByTime);
		while (enumerator.HasNextElement())
		{
			ref MinListElement listElement = ref enumerator.GetNextElementHeader();
			listElement.Value -= eventTime;
		}
		timeManager.EventsByTime.MinValue -= eventTime;
		timeManager.BaseTime = environment.TimeOfLastPsi;
		environment.SimulatePsi();
		timeManager.InsertEvent(this, environment.TimeOfNextPsi);
	}
}
