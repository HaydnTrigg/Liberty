namespace Liberty.Physics.Utility;

internal class SerialSet<T> : ValueHash where T : class, ISerialNumbered
{
	protected override bool AreEqual(object first, object second) { return first == second; }
	protected int ElementToHashIndex(T element) { return FastHashIndex(element.SerialNumber); }

	public void AddElement(T element)
	{
		base.AddWithHashIndex(element, ElementToHashIndex(element));
	}

	public void RemoveElement(T element)
	{
		base.RemoveWithHashIndex(element, (uint)ElementToHashIndex(element));
	}

	public SerialSet(int initialSize) : base(initialSize) { }
}
