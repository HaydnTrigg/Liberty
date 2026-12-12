namespace Liberty.Physics.Utility;

internal interface IActiveSetListener<T> where T : class, ISerialNumbered
{
	void ElementAdded(T element);
	void ElementRemoved(T element);
	void ActiveSetIsGoingToBeDeleted();
}
