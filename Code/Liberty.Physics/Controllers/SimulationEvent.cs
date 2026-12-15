using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Controllers;

internal class SimulationEvent
{
	public float DeltaTime;
	public float InverseDeltaTime;
	public PhysicsEnvironment Environment;
	private SimulationUnit? _simulatedUnit;
	public SimulationUnit SimulatedUnit
	{
		get => _simulatedUnit ?? throw new InvalidOperationException("No simulation unit is running its controllers.");
		set => _simulatedUnit = value;
	}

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
