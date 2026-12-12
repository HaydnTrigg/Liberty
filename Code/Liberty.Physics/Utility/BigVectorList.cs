namespace Liberty.Physics.Utility;

internal class BigVectorList<T>
{
	public int Capacity;
	public int ElementCount;
	public T[] Elements;

	public void Grow()
	{
		int elementIndex;
		T[] newElements = new T[2 * (Capacity + 1)];
		Capacity = Capacity * 2 + 1;
		for (elementIndex = 0; elementIndex < ElementCount; elementIndex++)
		{
			newElements[elementIndex] = Elements[elementIndex];
		}
		Elements = newElements;
	}

	private void EnsureCapacity()
	{
		if (ElementCount >= Capacity)
		{
			this.Grow();
		}
	}

	public BigVectorList(int capacity = 0)
	{
		Capacity = capacity;
		ElementCount = 0;
		Elements = capacity != 0 ? new T[capacity] : null;
	}

	public int Count()
	{
		return ElementCount;
	}

	public int Add(T element)
	{
		EnsureCapacity();
		Elements[ElementCount] = element;
		return ElementCount++;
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

	public T ElementAt(int index)
	{
		return Elements[index];
	}
}
