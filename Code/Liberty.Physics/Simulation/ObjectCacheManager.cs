namespace Liberty.Physics.Simulation;

internal class ObjectCacheManager
{
	internal int _cacheObjectCount;
	internal int _reuseLoopIndex;
	internal ObjectCache[] _cacheObjects;

	public ObjectCache CacheObjectAt(int index)
	{
		return _cacheObjects[index];
	}

	public static void InvalidCacheObject(RealObject realObject)
	{
		if (realObject._cacheObject != null)
		{
			realObject._cacheObject._realObject = null;
			realObject._cacheObject = null;
		}
	}

	public ObjectCache GetCacheObject(RealObject realObject)
	{
		ObjectCache cache;
		while ((cache = CacheObjectAt(_reuseLoopIndex))._referenceCount != 0)
		{
			_reuseLoopIndex = (_reuseLoopIndex + 1) & (_cacheObjectCount - 1);
		}
		_reuseLoopIndex = (_reuseLoopIndex + 1) & (_cacheObjectCount - 1);
		RealObject previousObject = cache._realObject;
		if (previousObject != null)
		{
			InvalidCacheObject(previousObject);
		}
		cache._realObject = realObject;
		realObject._cacheObject = cache;

		cache._validUntilTimeCode = 0;
		if (!realObject.Flags.ObjectMovementState.IsSimulated())
		{
			cache.UpdateCacheObject();
		}

		return cache;
	}

	public ObjectCacheManager(int numberOfCacheElements)
	{
		_cacheObjectCount = numberOfCacheElements;
		this._cacheObjects = new ObjectCache[numberOfCacheElements];
		for (int cacheIndex = 0; cacheIndex < numberOfCacheElements; cacheIndex++)
		{
			_cacheObjects[cacheIndex] = new ObjectCache();
		}
		_reuseLoopIndex = 0;
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		int cacheIndex;
		for (cacheIndex = 0; cacheIndex < _cacheObjectCount; cacheIndex++)
		{
			ObjectCache cache = CacheObjectAt(cacheIndex);
			if (cache._realObject != null)
			{
				InvalidCacheObject(cache._realObject);
			}
		}
		_cacheObjects = null;
	}
}
