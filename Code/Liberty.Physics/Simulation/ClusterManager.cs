namespace Liberty.Physics.Simulation;

internal class ClusterManager
{
	private Cluster _rootCluster;

	public Cluster GetRootCluster()
	{
		return _rootCluster;
	}

	public ClusterManager(PhysicsEnvironment environment)
	{
		_rootCluster = new Cluster(environment);
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		_rootCluster.Delete(); _rootCluster = null;
	}
}
