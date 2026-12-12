namespace Liberty.Physics.Utility;

internal class ActiveSet<T> : SerialSet<T> where T : class, ISerialNumbered
{
	protected VectorList<IActiveSetListener<T>> Listeners = new VectorList<IActiveSetListener<T>>();

	public new void AddElement(T element)
	{
		base.AddElement(element);
		for (int listenerIndex = Listeners.Count() - 1; listenerIndex >= 0; listenerIndex--)
		{
			IActiveSetListener<T> listener = Listeners.ElementAt(listenerIndex);
			listener.ElementAdded(element);
		}
	}

	public new void RemoveElement(T element)
	{
		base.RemoveElement(element);
		for (int listenerIndex = Listeners.Count() - 1; listenerIndex >= 0; listenerIndex--)
		{
			IActiveSetListener<T> listener = Listeners.ElementAt(listenerIndex);
			listener.ElementRemoved(element);
		}
	}

	protected override void Destruct()
	{
		for (int listenerIndex = Listeners.Count() - 1; listenerIndex >= 0; listenerIndex--)
		{
			IActiveSetListener<T> listener = Listeners.ElementAt(listenerIndex);
			listener.ActiveSetIsGoingToBeDeleted();
		}
		base.Destruct();
	}

	public ActiveSet(int initialSize) : base(initialSize) { }

	public void AddListener(IActiveSetListener<T> listener)
	{
		Listeners.Add(listener);
	}

	public void RemoveListener(IActiveSetListener<T> listener)
	{
		Listeners.Remove(listener);
	}
}
