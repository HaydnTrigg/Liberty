using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class HullManagerBaseGradient
{
	public PhysicsTime LastUpdateTime;
	public float Gradient;
	public float CenterGradient;
	public float HullValueAtLastUpdate;
	public float HullCenterValueAtLastUpdate;
	public float HullValueNextPsi;
	public int TimeOfNextReset;

	public HullManagerBaseGradient() { LastUpdateTime = new PhysicsTime(0.0f); }
}
