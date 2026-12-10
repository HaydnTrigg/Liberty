global using static Liberty.Physics.ivu_types;
global using static Liberty.Physics.IVP_BOOL;
global using static Liberty.Physics.IVP_RETURN_TYPE;

using System;

namespace Liberty.Physics;

public enum IVP_BOOL
{
	IVP_FALSE = 0,
	IVP_TRUE = 1,
}

public enum IVP_RETURN_TYPE
{
	IVP_FAULT = 0,
	IVP_OK = 1,
}

public struct IVP_Time
{
	private float seconds;
	private float sub_seconds;

	public void operator +=(float val)
	{
		sub_seconds += val;
		while (sub_seconds > 1.0f) { seconds++; sub_seconds -= 1.0f; }
	}

	public readonly float get_seconds() { return seconds; }
	public readonly float get_time() { return seconds + sub_seconds; }

	public static float operator -(IVP_Time a, IVP_Time b) { return (a.seconds - b.seconds) + a.sub_seconds - b.sub_seconds; }

	public void operator -=(IVP_Time b)
	{
		this.seconds -= b.seconds; this.sub_seconds -= b.sub_seconds;
		while (sub_seconds > 1.0f) { seconds++; sub_seconds -= 1.0f; }
		while (sub_seconds < 0.0f) { seconds--; sub_seconds += 1.0f; }
	}

	public static IVP_Time operator +(IVP_Time t, float val)
	{
		IVP_Time result = default; result.seconds = t.seconds; result.sub_seconds = t.sub_seconds + val;
		while (result.sub_seconds > 1.0f) { result.seconds++; result.sub_seconds -= 1.0f; }
		return result;
	}

	public IVP_Time(float time) { int whole = ToInt(time); seconds = whole; sub_seconds = time - whole; }

	public static implicit operator IVP_Time(float time) => new IVP_Time(time);
}

public static partial class ivu_types
{
	public const string IVP_NO_ERROR = null;

	public const float P_FLOAT_EPS = 1e-10f;
	public const float P_FLOAT_RES = 1e-6f;
	public const float P_FLOAT_MAX = 1e20f;

	public const float IVP_PI = 3.14159265358979323846f;
	public const float IVP_PI_2 = 1.57079632679489661923f;
	public const float P_DOUBLE_MAX = P_FLOAT_MAX;
	public const float P_DOUBLE_RES = P_FLOAT_RES;
	public const float IVP_3D_SOLVER_NULLSTELLE_EPS = 3e-3f;
	public const float P_DOUBLE_EPS = P_FLOAT_EPS;
	public const float P_MAX_WORLD_DOUBLE = 3000.0f;

	public const float P_MAX_OBJECT_SIZE = 1000.0f;
	public const float P_MIN_EDGE_LEN = 0.01f;
	public const float P_RES_EPS = P_MAX_WORLD_DOUBLE * P_DOUBLE_RES;

	public static Exception ivp_fatal_error() => throw new InvalidOperationException("IVP fatal error");

	public static IVP_BOOL ivp_bool(bool condition) => condition ? IVP_TRUE : IVP_FALSE;

	public static int ivp_int(bool condition) => condition ? 1 : 0;
}
