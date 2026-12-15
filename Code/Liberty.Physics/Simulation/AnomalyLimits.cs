using Liberty.Engine.Mathematics;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class AnomalyLimits
{
	public float MaxVelocity;
	public int MaxCollisionsPerPsi;
	public float MaxAngularVelocityPerPsi;

	public float GetMaxVelocity() { return MaxVelocity; }
	public float GetMaxAngularVelocityPerPsi() { return MaxAngularVelocityPerPsi; }
	public int GetMaxCollisionsPerPsi() { return MaxCollisionsPerPsi; }

	public AnomalyLimits()
	{
		MaxVelocity = 2000.0f;
		MaxAngularVelocityPerPsi = (float)(MathConstants.Pi * 0.5f);
		MaxCollisionsPerPsi = 70000;
	}

	public virtual void EnvironmentWillBeDeleted()
	{
	}
}
