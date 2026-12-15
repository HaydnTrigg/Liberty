namespace Liberty.Physics.Simulation;

internal class RealObjectFast : RealObjectFastStatic
{
	internal ObjectCache? _cacheObject;
	internal HullManagerBase _hullManager;

	public RealObjectFastFlags Flags;

	public RealObjectFast(Cluster parentCluster) : base(parentCluster)
	{
		_hullManager = new HullManager();
	}
}
