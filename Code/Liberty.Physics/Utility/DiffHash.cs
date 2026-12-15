using System;

namespace Liberty.Physics.Utility;

internal ref struct DiffHash<TComparer, TBase, TSearch>
	where TComparer : IDiffHashComparer<TBase, TSearch>
	where TBase : class, IIndexedVectorListElement
{
	public Span<short> HashToVectorIndex;
	public int HashMask;
	public IndexedVectorList<TBase> BaseVector;
	public int FoundCount;

	public DiffHash(IndexedVectorList<TBase> baseVector, Span<short> buffer, int bufferSize, TSearch reference)
	{
		if (bufferSize <= baseVector.Count())
		{
			int allocatedSize = bufferSize;
			while (allocatedSize <= (baseVector.Count() << 1)) allocatedSize <<= 1;
			HashMask = allocatedSize - 1;
			HashToVectorIndex = new short[allocatedSize];
		}
		else
		{
			HashMask = bufferSize - 1;
			HashToVectorIndex = buffer;
		}
		FoundCount = 0;
		BaseVector = baseVector;
		for (int pairIndex = HashMask >> 1; pairIndex >= 0; pairIndex--)
		{
			HashToVectorIndex[2 * pairIndex] = -1;
			HashToVectorIndex[2 * pairIndex + 1] = -1;
		}

		{
			for (int vectorIndex = BaseVector.Count() - 1; vectorIndex >= 0; vectorIndex--)
			{
				TBase element = BaseVector.ElementAt(vectorIndex);
				for (int slot = TComparer.CalculateHashIndex(element, reference); ; slot++)
				{
					slot &= HashMask;
					if (HashToVectorIndex[slot] == -1)
					{
						HashToVectorIndex[slot] = (short)vectorIndex;
						break;
					}
				}
			}
		}
	}

	public TBase? FindAndMoveToFront(TSearch search, TSearch reference)
	{
		for (int slot = TComparer.CalculateHashIndex(search); ; slot++)
		{
			slot &= HashMask;
			int vectorIndex = HashToVectorIndex[slot];
			if (vectorIndex == -1)
			{
				return null;
			}
			TBase baseElement = BaseVector.ElementAt(vectorIndex);
			if (!TComparer.AreEqual(baseElement, search))
			{
				continue;
			}
			if (vectorIndex > FoundCount)
			{
				TBase firstUnfound = BaseVector.ElementAt(FoundCount);
				for (int unfoundSlot = TComparer.CalculateHashIndex(firstUnfound, reference); ; unfoundSlot++)
				{
					unfoundSlot &= HashMask;
					if (HashToVectorIndex[unfoundSlot] != FoundCount)
					{
						continue;
					}
					HashToVectorIndex[unfoundSlot] = (short)vectorIndex;
					HashToVectorIndex[slot] = (short)FoundCount;
					BaseVector.SwapElements(FoundCount, vectorIndex);
					break;
				}
			}
			FoundCount++;
			return baseElement;
		}
	}
}
