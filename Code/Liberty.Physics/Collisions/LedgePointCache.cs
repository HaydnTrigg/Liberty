using System;
using Liberty.Physics.Simulation;

namespace Liberty.Physics.Collisions;

internal class LedgePointCache
{
	public readonly CompactLedge CompactLedge;

	public readonly ObjectCache CacheObject;
	public readonly RealObject OwnerObject;

	private RealSynapse? _synapse;
	public RealSynapse Synapse
	{
		get => _synapse ?? throw new InvalidOperationException("The cache works for no synapse.");
		set => _synapse = value;
	}

	public void RemoveReference() => CacheObject.RemoveReference();

	public LedgePointCache(RealObject realObject, CompactLedge ledge)
	{
		CompactLedge = ledge;
		CacheObject = realObject.GetCacheObject();
		OwnerObject = realObject;
	}
}
