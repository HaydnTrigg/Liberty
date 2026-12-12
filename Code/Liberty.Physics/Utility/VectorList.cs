namespace Liberty.Physics.Utility;

internal class VectorList<T> : VectorListBase<T>
{
	public void EnsureCapacity()
	{
		if (ElementCount >= Capacity)
		{
			this.Grow();
		}
	}

	protected VectorList(int capacity, bool preallocated) : base(capacity, preallocated) { }

	public VectorList(int capacity = 0) : base(capacity, false) { }

	public void Clear()
	{
		if (!ElementsPreallocated)
		{
			Elements = null;
			Capacity = 0;
		}
		ElementCount = 0;
	}

	public void RemoveAll()
	{
		ElementCount = 0;
	}

	public int Count()
	{
		return ElementCount;
	}

	public int IndexOf(T element)
	{
		int elementIndex;
		for (elementIndex = ElementCount - 1; elementIndex >= 0; elementIndex--)
		{
			if (AreSame(Elements[elementIndex], element)) break;
		}
		return elementIndex;
	}

	public int Add(T element)
	{
		EnsureCapacity();
		Elements[ElementCount] = element;
		return ElementCount++;
	}

	public void SwapElements(int firstIndex, int secondIndex)
	{
		T buffer = Elements[firstIndex];
		Elements[firstIndex] = Elements[secondIndex];
		Elements[secondIndex] = buffer;
		return;
	}

	public void RemoveAt(int index)
	{
		int slot = index;
		while (slot < ElementCount - 1)
		{
			Elements[slot] = Elements[slot + 1];
			slot++;
		}
		ElementCount--;
	}

	public void Remove(T element)
	{
		int index = this.IndexOf(element);
		ElementCount--;
		while (index < ElementCount)
		{
			Elements[index] = Elements[index + 1];
			index++;
		}
	}

	public T ElementAt(int index)
	{
		return Elements[index];
	}
}
