global using static Liberty.Physics.ivp_physics;

namespace Liberty.Physics;

public static partial class ivp_physics
{
	public const float IVP_MAX_DELTA_PSI_TIME = 1.0f / 10.0f;
	public const float IVP_MIN_DELTA_PSI_TIME = 1.0f / 200.0f;
}
