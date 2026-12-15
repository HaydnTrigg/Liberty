namespace Liberty.Physics.Utility;

internal class IntrusiveList<T> where T : class, IIntrusiveListElement<T>
{
	public T? First;

	public void Insert(T element)
	{
		element.Next = this.First;
		if (First != null)
		{
			First.Previous = element;
		}
		element.Previous = null;
		First = element;
	}

	public void Remove(T element)
	{
		T removed = element;
		T? neighbor;
		if ((neighbor = removed.Previous) != null)
		{
			neighbor.Next = removed.Next;
		}
		else
		{
			First = removed.Next;
		}
		if ((neighbor = removed.Next) != null)
		{
			neighbor.Previous = removed.Previous;
		}
		removed.Next = null;
	}

	public IntrusiveList()
	{
		First = null;
	}
}
