namespace Liberty.Physics.Utility;

internal class MinHashElement
{
	public MinHashElement? Next;
	public float Value;
	public int SortIndex;
	public required object Element;
}
