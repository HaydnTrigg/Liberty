using System.Collections.Generic;

namespace Liberty.Physics.Utility;

internal sealed class IndexedVectorList<T>(int capacity = 0) where T : class, IIndexedVectorListElement
{
	private readonly List<T> _elements = new(capacity);

	public int Count => _elements.Count;

	public T this[int index] => _elements[index];

	public void Clear() => _elements.Clear();

	public int IndexOf(T element)
	{
		int firstListIndex = element.GetIndexInList(0);
		if (firstListIndex >= 0 && firstListIndex < Count && _elements[firstListIndex] == element) return firstListIndex;
		return element.GetIndexInList(1);
	}

	public void Add(T element)
	{
		element.SetIndexInList(-1, Count);
		_elements.Add(element);
	}

	public void SwapElements(int firstIndex, int secondIndex)
	{
		T first = _elements[firstIndex];
		T second = _elements[secondIndex];
		_elements[firstIndex] = second;
		_elements[secondIndex] = first;
		first.SetIndexInList(firstIndex, secondIndex);
		second.SetIndexInList(secondIndex, firstIndex);
	}

	public void RemoveAndAllowResort(T element)
	{
		int index = IndexOf(element);
		int lastIndex = Count - 1;
		if (lastIndex > index)
		{
			T last = _elements[lastIndex];
			_elements[index] = last;
			last.SetIndexInList(lastIndex, index);
		}
		_elements.RemoveAt(lastIndex);
		element.SetIndexInList(index, -1);
	}
}
