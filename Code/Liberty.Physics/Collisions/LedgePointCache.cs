using Liberty.Physics.Simulation;

namespace Liberty.Physics.Collisions;

internal class LedgePointCache
{
	internal CompactLedge _compactLedge;

	public ObjectCache CacheObject;
	public RealObject OwnerObject;

	public RealSynapse Synapse;

	public CompactLedge GetCompactLedge() { return _compactLedge; }
	public ObjectCache GetObjectCache() { return this.CacheObject; }
	public Core GetCore() { return this.OwnerObject.GetCore(); }

	public void Initialize(RealObject realObject, CompactLedge ledge)
	{
		_compactLedge = ledge;
		CacheObject = realObject.GetCacheObject();
		OwnerObject = realObject;
	}

	public void RemoveReference()
	{
		CacheObject.RemoveReference();
	}

	public LedgePointCache(RealObject realObject, CompactLedge ledge)
	{
		this.Initialize(realObject, ledge);
	}

	public LedgePointCache() { }
}
