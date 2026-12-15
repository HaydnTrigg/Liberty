namespace Liberty.Physics.Utility;

internal class MinListEnumerator
{
	private MinList _minList;
	private uint _nextIndex;

	public MinListEnumerator(MinList minList)
	{
		_minList = minList;
		_nextIndex = minList.FirstElement;
	}

	public object? GetNextElement()
	{
		object? element;
		if (_nextIndex != MinList.Unused)
		{
			element = _minList._elements[_nextIndex].Element;
			_nextIndex = _minList._elements[_nextIndex].Next;
		}
		else
		{
			element = null;
		}
		return element;
	}

	public bool HasNextElement()
	{
		return _nextIndex != MinList.Unused;
	}

	public ref MinListElement GetNextElementHeader()
	{
		ref MinListElement entry = ref _minList._elements[_nextIndex];
		_nextIndex = entry.Next;
		return ref entry;
	}
}
