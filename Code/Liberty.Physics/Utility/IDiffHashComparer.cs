namespace Liberty.Physics.Utility;

internal interface IDiffHashComparer<TBase, TSearch>
{
	static abstract int CalculateHashIndex(TSearch search);

	static abstract int CalculateHashIndex(TBase element, TSearch reference);

	static abstract bool AreEqual(TBase element, TSearch search);
}
