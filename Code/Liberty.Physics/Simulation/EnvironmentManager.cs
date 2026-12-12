using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class EnvironmentManager
{
	public VectorList<PhysicsEnvironment> Environments = new VectorList<PhysicsEnvironment>();

	private EnvironmentManager()
	{
		Environments.Elements = null;
	}

	public PhysicsEnvironment CreateEnvironment(ApplicationEnvironment applicationEnvironment)
	{
		PhysicsEnvironment environment = new PhysicsEnvironment(this, applicationEnvironment);
		return environment;
	}

	private static readonly EnvironmentManager s_staticEnvironmentManager = new EnvironmentManager();

	public static EnvironmentManager GetEnvironmentManager()
	{
		return (s_staticEnvironmentManager);
	}
}
