namespace Liberty.Physics.Utility;

internal struct MinListElement
{
	public ushort SkipNext;
	public ushort SkipPrevious;
	public ushort Next;
	public ushort Previous;
	public float Value;
	public object Element;
}
