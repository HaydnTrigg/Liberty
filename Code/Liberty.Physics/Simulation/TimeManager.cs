using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class TimeManager
{
	public const float MaxDeltaPsiTime = 1.0f / 10.0f;
	public const float MinDeltaPsiTime = 1.0f / 200.0f;

	public readonly MinList EventsByTime;
	public PsiTimeEvent PsiEvent;
	public PhysicsTime BaseTime;

	public TimeManager()
	{
		this.EventsByTime = new MinList(16);
		this.PsiEvent = new PsiTimeEvent();

		this.InsertEvent(PsiEvent, 0.0f);
	}

	public void Delete()
	{
		while (EventsByTime.HasElements())
		{
			GetNextEvent();
		}
	}

	public void InsertEvent(TimeEvent @event, PhysicsTime time)
	{
		float eventTime = time - BaseTime;
		@event.MinListIndex = (int)this.EventsByTime.Add(@event, eventTime);
	}

	public void RemoveEvent(TimeEvent @event) => this.EventsByTime.RemoveElement((uint)@event.MinListIndex);

	private TimeEvent? GetNextEvent()
	{
		if (EventsByTime.HasElements())
		{
			TimeEvent @event = (TimeEvent)this.EventsByTime.FindMinElement();
			this.EventsByTime.RemoveElement((uint)@event.MinListIndex);
			return @event;
		}
		return null;
	}

	public void SimulateVariableTimeStep(PhysicsEnvironment environment, float deltaTime)
	{
		if (deltaTime < MinDeltaPsiTime)
		{
			deltaTime = MinDeltaPsiTime;
		}

		if (deltaTime > MaxDeltaPsiTime)
		{
			deltaTime = MaxDeltaPsiTime;
		}

		int psiCounter = 0;
		while (true)
		{
			float eventTime = EventsByTime.FindMinValue();
			TimeEvent @event = (TimeEvent)EventsByTime.FindMinElement();

			SetEnvironmentTime(environment, BaseTime + eventTime);

			if (@event == PsiEvent)
			{
				psiCounter++;
				if (psiCounter == 2)
				{
					break;
				}
				environment.DeltaPsiTime = deltaTime;
			}
			EventsByTime.RemoveElement((uint)@event.MinListIndex);
			@event.MinListIndex = MinList.Unused;

			@event.SimulateTimeEvent(environment);
		}
	}

	public void SetEnvironmentTime(PhysicsEnvironment environment, PhysicsTime time) => environment.SetCurrentTime(time);
}
