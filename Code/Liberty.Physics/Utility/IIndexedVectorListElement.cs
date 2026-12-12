namespace Liberty.Physics.Utility;

internal interface IIndexedVectorListElement
{
	int GetIndexInList(int listSlot);
	void SetIndexInList(int oldIndex, int newIndex);
}
