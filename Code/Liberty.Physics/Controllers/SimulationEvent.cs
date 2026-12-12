using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Controllers;

internal class SimulationEvent
{
	public float DeltaTime;
	public float InverseDeltaTime;
	public PhysicsEnvironment Environment;
	public SimulationUnit SimulatedUnit;

	public SimulationEvent(PhysicsEnvironment environment, float deltaTime)
	{
		Environment = environment;
		if (deltaTime > NumericLimits.FloatEpsilon)
		{
			DeltaTime = deltaTime;
			InverseDeltaTime = 1.0f / deltaTime;
		}
		else
		{
			DeltaTime = environment.GetDeltaPsiTime(); InverseDeltaTime = environment.GetInverseDeltaPsiTime();
		}
	}

	public SimulationEvent(PhysicsEnvironment environment)
	{
		Environment = environment; DeltaTime = environment.GetDeltaPsiTime(); InverseDeltaTime = environment.GetInverseDeltaPsiTime();
	}
}
