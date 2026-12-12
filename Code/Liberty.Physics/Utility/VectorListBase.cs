using System.Collections.Generic;

namespace Liberty.Physics.Utility;

internal abstract class VectorListBase<T>
{
	public ushort Capacity;
	public ushort ElementCount;
	public T[] Elements;
	protected bool ElementsPreallocated;

	public void Grow()
	{
		int elementIndex;
		T[] newElements = new T[2 * (Capacity + 1)];
		Capacity = (ushort)(Capacity * 2 + 1);
		for (elementIndex = 0; elementIndex < ElementCount; elementIndex++)
		{
			newElements[elementIndex] = Elements[elementIndex];
		}
		ElementsPreallocated = false;
		Elements = newElements;
	}

	protected VectorListBase(int capacity, bool preallocated)
	{
		Capacity = (ushort)capacity;
		ElementCount = 0;
		Elements = capacity != 0 ? new T[capacity] : null;
		ElementsPreallocated = preallocated;
	}

	protected static bool AreSame(T first, T second) => EqualityComparer<T>.Default.Equals(first, second);
}
