using Liberty.Platform;

namespace Liberty.Physics.Utility;

internal struct PhysicsTime
{
	private float _seconds;
	private float _subSeconds;

	public void operator +=(float delta)
	{
		_subSeconds += delta;
		while (_subSeconds > 1.0f) { _seconds++; _subSeconds -= 1.0f; }
	}

	public readonly float GetSeconds() { return _seconds; }
	public readonly float GetTime() { return _seconds + _subSeconds; }

	public static float operator -(PhysicsTime left, PhysicsTime right) { return (left._seconds - right._seconds) + left._subSeconds - right._subSeconds; }

	public void operator -=(PhysicsTime other)
	{
		_seconds -= other._seconds; _subSeconds -= other._subSeconds;
		while (_subSeconds > 1.0f) { _seconds++; _subSeconds -= 1.0f; }
		while (_subSeconds < 0.0f) { _seconds--; _subSeconds += 1.0f; }
	}

	public static PhysicsTime operator +(PhysicsTime time, float delta)
	{
		PhysicsTime result = default; result._seconds = time._seconds; result._subSeconds = time._subSeconds + delta;
		while (result._subSeconds > 1.0f) { result._seconds++; result._subSeconds -= 1.0f; }
		return result;
	}

	public PhysicsTime(float time) { int whole = FloatConversion.FloatToInt(time); _seconds = whole; _subSeconds = time - whole; }

	public static implicit operator PhysicsTime(float time) => new PhysicsTime(time);
}
