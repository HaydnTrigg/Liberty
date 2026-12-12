using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class TimeManager
{
	public const float MaxDeltaPsiTime = 1.0f / 10.0f;
	public const float MinDeltaPsiTime = 1.0f / 200.0f;

	public EventManager TimeEventManager;
	public MinList EventsByTime;
	public PsiTimeEvent PsiEvent;
	public PhysicsTime BaseTime;

	public TimeManager()
	{
		TimeEventManager = new StandardEventManager();
		this.EventsByTime = new MinList(16);
		this.PsiEvent = new PsiTimeEvent();

		this.InsertEvent(PsiEvent, 0.0f);
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		while (EventsByTime.HasElements())
		{
			GetNextEvent();
		}
		this.TimeEventManager = null;
		this.EventsByTime = null;
	}

	public void InsertEvent(TimeEvent @event, PhysicsTime time)
	{
		float eventTime = time - BaseTime;
		@event.MinListIndex = (int)this.EventsByTime.Add(@event, eventTime);
	}

	public void RemoveEvent(TimeEvent @event)
	{
		this.EventsByTime.RemoveElement((uint)@event.MinListIndex);
	}

	private TimeEvent GetNextEvent()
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

		TimeEventManager.SimulateVariableTimeStep(this, environment, PsiEvent, deltaTime);
	}

	public void SetEnvironmentTime(PhysicsEnvironment environment, PhysicsTime time)
	{
		environment.SetCurrentTime(time);
	}
}
