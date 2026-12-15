namespace Liberty.Physics.Utility;

internal struct ValueHashStoreElement<TValue>
{
	public uint HashIndex;
	public object? Key;
	public TValue Value;
}
