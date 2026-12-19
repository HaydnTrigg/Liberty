namespace Liberty.Physics.Simulation;

internal class RealObjectFast : RealObjectFastStatic
{
	internal ObjectCache? _cacheObject;
	public readonly HullManager HullManager = new();

	public RealObjectFastFlags Flags;

	public RealObjectFast(Cluster parentCluster) : base(parentCluster)
	{
	}
}
