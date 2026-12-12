namespace Liberty.Physics.Utility;

internal class IndexedVectorList<T> : VectorListBase<T> where T : class, IIndexedVectorListElement
{
	private void EnsureCapacity()
	{
		if (ElementCount >= Capacity)
		{
			this.Grow();
		}
	}

	public IndexedVectorList(int size = 0) : base(size, false) { }

	public void Clear()
	{
		if (!ElementsPreallocated)
		{
			Elements = null;
			Capacity = 0;
		}
		ElementCount = 0;
	}

	public int Count()
	{
		return ElementCount;
	}

	public int IndexOf(T element)
	{
		int firstListIndex = element.GetIndexInList(0);
		if (firstListIndex >= 0 && firstListIndex < ElementCount && ElementAt(firstListIndex) == element) return firstListIndex;
		return element.GetIndexInList(1);
	}

	public int Add(T element)
	{
		EnsureCapacity();
		Elements[ElementCount] = element;
		element.SetIndexInList(-1, ElementCount);
		return ElementCount++;
	}

	public void SwapElements(int firstIndex, int secondIndex)
	{
		T first = Elements[firstIndex];
		T second = Elements[secondIndex];
		Elements[firstIndex] = second;
		Elements[secondIndex] = first;
		first.SetIndexInList(firstIndex, secondIndex);
		second.SetIndexInList(secondIndex, firstIndex);
		return;
	}

	public void RemoveAndAllowResort(T element)
	{
		int index = this.IndexOf(element);
		ElementCount--;
		if (ElementCount > index)
		{
			T last = Elements[ElementCount];
			Elements[index] = last;
			last.SetIndexInList(ElementCount, index);
		}
		element.SetIndexInList(index, -1);
	}

	public T ElementAt(int index)
	{
		return Elements[index];
	}
}
