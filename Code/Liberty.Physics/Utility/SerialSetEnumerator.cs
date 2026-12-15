namespace Liberty.Physics.Utility;

internal struct SerialSetEnumerator<T> where T : class
{
	private int _index;

	public SerialSetEnumerator(ValueHash hash)
	{
		_index = hash.SlotCount() - 1;
	}

	public T? GetNextElement(ValueHash hash)
	{
		while (true)
		{
			if (_index < 0) return null;
			T? element = (T?)hash.ElementAt(_index--);
			if (element != null) return element;
		}
	}
}
