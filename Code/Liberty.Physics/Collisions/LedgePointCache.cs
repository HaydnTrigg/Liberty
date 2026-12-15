using System;
using Liberty.Physics.Simulation;

namespace Liberty.Physics.Collisions;

internal class LedgePointCache
{
	internal readonly CompactLedge _compactLedge;

	public readonly ObjectCache CacheObject;
	public readonly RealObject OwnerObject;

	private RealSynapse? _synapse;
	public RealSynapse Synapse
	{
		get => _synapse ?? throw new InvalidOperationException("The cache works for no synapse.");
		set => _synapse = value;
	}

	public CompactLedge GetCompactLedge() { return _compactLedge; }
	public ObjectCache GetObjectCache() { return this.CacheObject; }
	public Core GetCore() { return this.OwnerObject.GetCore(); }

	public void RemoveReference()
	{
		CacheObject.RemoveReference();
	}

	public LedgePointCache(RealObject realObject, CompactLedge ledge)
	{
		_compactLedge = ledge;
		CacheObject = realObject.GetCacheObject();
		OwnerObject = realObject;
	}
}
